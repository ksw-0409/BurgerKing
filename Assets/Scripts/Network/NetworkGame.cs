using System;
using System.IO;
using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Network
{
    // 연결과 게임을 잇는다. 호스트는 클라이언트 요청을 규칙으로 판정하고 상태를 보내며,
    // 클라이언트는 받은 상태를 복사본에 반영한다. 위치와 활동은 양쪽이 최신 값을 주고받는다.
    // 연결 자체는 메뉴에서 만들어 NetworkSession이 들고 있다.
    public class NetworkGame : MonoBehaviour
    {
        private const float PlayerStateInterval = 0.05f;
        private const int ClientPlayerId = 1;
        private const string RuleFailedReason = "REQUEST FAILED - TRY AGAIN";
        private const string UnknownRequestReason = "UNKNOWN REQUEST";
        private const string TooFarReason = "TOO FAR AWAY";
        private const double UnstableAfterSeconds = 2.0;   // 끊김으로 판단하는 시간(5초)보다 먼저 알린다
        // 왼쪽에서 시작하는 호스트가 Boy, 오른쪽에서 시작하는 클라이언트가 Girl이다.
        private const PlayerCharacter HostCharacter = PlayerCharacter.Boy;
        private const PlayerCharacter ClientCharacter = PlayerCharacter.Girl;
        private const string RemoteLeftText = "PLAYER 2 LEFT - WAITING TO REJOIN";
        private const string RemoteLeftAfterMatchText = "PLAYER 2 LEFT";
        private const string RemoteRejoinedText = "PLAYER 2 REJOINED";
        private const string RejoinedText = "REJOINED THE KITCHEN";

        [SerializeField] private PlayerAvatar localPlayer;
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private Vector2 hostStart = new Vector2(-4f, 0f);
        [SerializeField] private Vector2 clientStart = new Vector2(4f, 0f);
        [Tooltip("시연용: 클라이언트가 미니게임 결과를 변조해 보낸다. 에디터와 개발 빌드에서만 동작하며 플레이 중 F9로 바꾼다")]
        [SerializeField] private ResultTamperMode tamper = ResultTamperMode.None;

        private static GameManager Game => GameManager.Instance;

        private NetworkSession session;
        private NetPeer peer;
        private ClientCommands clientCommands;
        private RemotePlayerView remote;
        private PlayerAvatar remoteAvatar;
        private Rigidbody2D localBody;
        private float nextPlayerStateTime;
        private bool snapshotDirty;
        private bool hostMatchStarted;
        private bool warnedUnstable;
        // 호스트만: 상대가 지금 판에 들어와 있는지, 그리고 나갔다 들어올 때 되돌려 줄 상대의 자리.
        // 상대 손의 물건은 주방 상태(KitchenState)에 남아 있으므로 따로 기억하지 않는다.
        private bool clientPresent;
        private readonly PlayerSlotRecord clientRecord = new PlayerSlotRecord();
        // 호스트만: 상대 위치 패킷의 검증. 통과한 마지막 위치로 상호작용 거리도 잰다.
        private MovementVerifier clientMovement;
        private ViolationCounter clientViolations;

        private bool IsHost => session != null && session.Mode == SessionMode.Host;
        // 주방 상태에서 내 손을 찾을 번호. 클라이언트만 1이고 호스트와 혼자 하기는 0이다.
        private int LocalPlayerId => session != null && session.Mode == SessionMode.Client ? ClientPlayerId : HostCommands.HostPlayerId;
        private int RemotePlayerId => LocalPlayerId == ClientPlayerId ? HostCommands.HostPlayerId : ClientPlayerId;

        // 테스트에서 네트워크 상태를 확인할 때 쓴다.
        public RemotePlayerView Remote => remote;

        private void Awake()
        {
            localBody = localPlayer.GetComponent<Rigidbody2D>();
            localPlayer.SetMovementLocked(true);   // 판이 시작될 때까지 움직이지 않는다
        }

        private void Start()
        {
            session = NetworkSession.Instance;
            // 손의 물건은 주방 상태가 원본이다. 상태가 바뀔 때마다 두 캐릭터의 손을 상태에 맞춘다.
            Game.State.Changed += ApplyHands;

            // 세션이 없으면 에디터에서 이 씬을 바로 실행한 경우다. 메뉴를 거치지 않고 혼자 하기로 시작한다.
            SessionMode mode = session != null ? session.Mode : SessionMode.Solo;
            switch (mode)
            {
                case SessionMode.Solo:
                    SetCharacter(localPlayer, session != null ? session.SoloCharacter : PlayerCharacter.Boy);
                    BeginLocalPlay(hostStart);
                    Game.StartMatch(new HostCommands(Game.Rules, Game.Notify), true);
                    break;
                case SessionMode.Host:
                    AttachSession();   // 클라이언트가 먼저 준비됐다면 여기서 바로 판이 시작된다
                    break;
                case SessionMode.Client:
                    AttachSession();
                    SendReliable(NetMessages.ClientReady());
                    break;
            }
        }

        private void AttachSession()
        {
            peer = session.Peer;
            session.Disconnected += OnSessionDisconnected;
            session.RemoteLeft += OnRemoteLeft;
            session.SetHandlers(OnReliableMessage, OnUnreliableMessage);
        }

        private void OnDestroy()
        {
            if (Game != null && Game.State != null)
            {
                Game.State.Changed -= MarkSnapshotDirty;
                Game.State.Changed -= ApplyHands;
                Game.State.Served -= ForwardServed;
            }
            if (Game != null) Game.MatchEnded -= ForwardMatchEnd;
            if (session != null)
            {
                session.Disconnected -= OnSessionDisconnected;
                session.RemoteLeft -= OnRemoteLeft;
                session.SetHandlers(null, null);
            }
        }

        // 끊기면 NetworkSession이 메뉴로 돌아간다. 씬이 바뀌는 다음 프레임까지 아무것도 보내지 않는다.
        private void OnSessionDisconnected(string reason) => peer = null;

        // 양쪽 씬이 모두 준비된 뒤에 시작해야, 먼저 끝난 쪽이 혼자 움직이거나 메시지가 유실되지 않는다.
        private void StartHostMatch()
        {
            if (hostMatchStarted) return;
            hostMatchStarted = true;

            Game.State.Changed += MarkSnapshotDirty;
            Game.State.Served += ForwardServed;
            Game.MatchEnded += ForwardMatchEnd;
            SetCharacter(localPlayer, HostCharacter);
            BeginLocalPlay(hostStart);
            Game.StartMatch(new HostCommands(Game.Rules, Game.Notify), true);
            session.MatchInProgress = true;   // 이제부터 상대가 나가도 판을 이어 간다
            SpawnRemote(clientStart, ClientCharacter);
            clientRecord.SetPosition(clientStart.x, clientStart.y);
            CreateMovementCheck();
            ResetMovementCheck(clientStart);
            SendClientStart(clientStart, false);
        }

        // 스냅샷(손의 물건 포함)을 먼저 보내고 시작 상태를 보낸다. 남은 시간과 위치는 호스트가 기억한 값이다.
        private void SendClientStart(Vector2 position, bool rejoin)
        {
            clientPresent = true;
            Vector2 hostPosition = localPlayer.transform.position;
            SendSnapshot();
            SendReliable(NetMessages.MatchStart(new MatchStartMessage
            {
                TimeLeft = Game.TimeLeft,
                X = position.x,
                Y = position.y,
                HostX = hostPosition.x,
                HostY = hostPosition.y,
                Rejoin = rejoin,
            }));
        }

        // 판 도중 상대가 나갔다. 하던 미니게임은 진행도 없이 닫아 선점을 풀고, 들고 왔던 재료는 규칙이 손에 돌려준다.
        // 상대 캐릭터는 숨겨 충돌체도 함께 꺼지게 한다. 호스트는 계속 움직이고 상호작용한다.
        private void OnRemoteLeft(string reason)
        {
            if (!clientPresent) return;
            clientPresent = false;
            warnedUnstable = false;

            if (remote != null && remote.HasReceived)
                clientRecord.SetPosition(remote.LastReceivedPosition.x, remote.LastReceivedPosition.y);
            Game.Rules.AbandonSessions(ClientPlayerId);
            if (remote != null) remote.gameObject.SetActive(false);

            Debug.Log($"[Network] 상대가 나갔습니다: {reason}", this);
            Game.Notify(Game.MatchOver ? RemoteLeftAfterMatchText : RemoteLeftText);
            Game.Alert(AlertKind.PlayerDisconnected);
        }

        // 나갔던 상대가 다시 들어와 게임 씬을 준비했다. 마지막 자리 근처의 빈자리에 놓는다.
        // 손의 물건은 주방 상태에 남아 있어 시작 전에 보내는 스냅샷으로 돌아간다.
        // 숨긴 상대 캐릭터는 자리 찾기에서 빠지므로, 겹침은 호스트 캐릭터와 벽만 본다.
        private void ResumeClient()
        {
            if (clientPresent || Game.MatchOver) return;

            Vector2 spot = SpawnPlacement.FindFree(new Vector2(clientRecord.X, clientRecord.Y), Game.Settings);
            clientRecord.SetPosition(spot.x, spot.y);
            ResetMovementCheck(spot);
            SendClientStart(spot, true);

            remote.gameObject.SetActive(true);
            remote.ResetTo(spot);
            ApplyHands();
            Game.Notify(RemoteRejoinedText);
        }

        // 두 캐릭터의 손을 주방 상태에 맞춘다. 화면의 손은 표시용 사본이고, 바꾸는 것은 호스트 규칙뿐이다.
        private void ApplyHands()
        {
            KitchenState state = Game.State;
            localPlayer.SetHeld(state.HeldOf(LocalPlayerId), state.TrailOf(LocalPlayerId));
            if (remoteAvatar != null) remoteAvatar.SetHeld(state.HeldOf(RemotePlayerId), state.TrailOf(RemotePlayerId));
        }

        // 2인 협동의 캐릭터는 역할(시작 위치)로 정해져 양쪽이 메시지 없이 같은 결과를 낸다.
        private static void SetCharacter(PlayerAvatar player, PlayerCharacter character)
        {
            var animator = player.GetComponent<PlayerSpriteAnimator>();
            if (animator != null) animator.SetCharacter(character);
        }

        private void BeginLocalPlay(Vector2 start)
        {
            // 호스트가 이 값으로 상대의 이동을 검증하므로 캐릭터도 설정의 속도로 움직인다
            localPlayer.GetComponent<PlayerMotor>().SetSpeed(Game.Settings.playerSpeed);
            localBody.position = start;
            localPlayer.transform.position = start;
            localPlayer.SetMovementLocked(false);
        }

        private void SpawnRemote(Vector2 start, PlayerCharacter character)
        {
            // 꺼진 부모 아래에 만들어, 입력 컴포넌트가 켜지기 전에 비활성화한다.
            var holder = new GameObject("RemotePlayerHolder");
            holder.SetActive(false);
            GameObject go = Instantiate(playerPrefab, start, Quaternion.identity, holder.transform);

            go.name = "RemotePlayer";
            go.GetComponent<PlayerMotor>().enabled = false;
            go.GetComponent<PlayerInteractor>().enabled = false;
            remote = go.AddComponent<RemotePlayerView>();
            remoteAvatar = go.GetComponent<PlayerAvatar>();
            SetCharacter(remoteAvatar, character);

            go.transform.SetParent(null, true);
            Destroy(holder);
            ApplyHands();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 시연용 변조 스위치. 인스펙터에서 바꾼 값도 바로 적용한다.
        private void Update()
        {
            if (clientCommands == null) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.f9Key.wasPressedThisFrame)
            {
                tamper = ResultTamper.Next(tamper);
                Game.Notify("TAMPER MODE: " + tamper);
            }
            clientCommands.Tamper = tamper;
        }
#endif

        private void LateUpdate()
        {
            if (peer == null) return;

            if (peer.IsConnected) FlushSnapshot();
            // 응답이 오지 않는 요청을 거절로 풀어 상호작용이 잠긴 채 남지 않게 한다
            clientCommands?.ExpirePending(Time.unscaledDeltaTime);

            if (peer.IsConnected && Game.MatchRunning)
            {
                WarnIfUnstable();
                if (Time.unscaledTime >= nextPlayerStateTime)
                {
                    nextPlayerStateTime = Time.unscaledTime + PlayerStateInterval;
                    SendPlayerState();
                }
            }

            // 이번 프레임에 쌓인 메시지를 다음 프레임까지 기다리지 않고 보낸다.
            peer.Update(Time.unscaledTimeAsDouble);
        }

        // 끊겼다고 처리되기 전에 상황을 알려, 갑자기 메뉴로 돌아간 것처럼 보이지 않게 한다.
        private void WarnIfUnstable()
        {
            bool silent = peer.SecondsSinceReceive(Time.unscaledTimeAsDouble) > UnstableAfterSeconds;
            if (silent && !warnedUnstable) Game.Notify("CONNECTION UNSTABLE...");
            warnedUnstable = silent;
        }

        private void SendPlayerState()
        {
            Vector2 position = localPlayer.transform.position;
            Vector2 velocity = localBody.linearVelocity;
            peer.SendUnreliable(NetMessages.PlayerState(new PlayerStateMessage
            {
                SentAt = Time.unscaledTime,
                X = position.x,
                Y = position.y,
                DirX = velocity.x,
                DirY = velocity.y,
                Activity = localPlayer.Activity,
            }), Time.unscaledTimeAsDouble);
        }

        private void MarkSnapshotDirty() => snapshotDirty = true;

        private void SendSnapshot()
        {
            snapshotDirty = false;
            SendReliable(NetMessages.StateSnapshot(Game.State.CreateSnapshot()));
        }

        // 응답이나 알림을 보내기 전에 부른다. 순서 보장 채널이므로 클라이언트는 항상 최신 상태를 먼저 받는다.
        private void FlushSnapshot()
        {
            if (snapshotDirty && peer != null && peer.IsConnected) SendSnapshot();
        }

        // 호스트는 상대가 나가 있는 동안 보낼 곳이 없다. 다시 들어오면 전체 스냅샷부터 보내므로 버려도 된다.
        private void SendReliable(byte[] payload)
        {
            if (peer == null || !peer.IsConnected) return;
            if (!peer.SendReliable(payload))
                Debug.LogError($"[Network] 메시지가 너무 커서 보내지 못했습니다: {(NetMessageType)payload[0]} {payload.Length}B", this);
        }

        private void ForwardServed(ServeResult result)
        {
            if (peer == null) return;
            FlushSnapshot();
            SendReliable(NetMessages.Notify(GameManager.ServedText(result)));
        }

        // 판이 끝났다. 마지막 상태를 먼저 보낸 뒤 결과를 보낸다. 이후에는 상대가 나가도 결과창에 남는다.
        private void ForwardMatchEnd(MatchResult result)
        {
            if (session != null) session.MatchFinished = true;
            if (peer == null) return;
            FlushSnapshot();
            SendReliable(NetMessages.MatchEnd(result));
        }

        // 위치와 활동만 받는다. 게임 상태(손의 물건 포함)를 바꾸는 메시지는 신뢰성 채널로만 온다.
        // 호스트는 상대 위치가 걸어서 갈 수 있는 곳인지 검증한 뒤에 적용한다.
        private void OnUnreliableMessage(byte[] payload) => HandleMessage(payload, (type, reader) =>
        {
            if (type != NetMessageType.PlayerState) return;

            var state = NetMessages.ReadPlayerState(reader);
            // 호스트는 다시 들어온 상대가 시작 상태를 받기 전까지 위치를 적용하지 않는다(나간 자리를 덮지 않게).
            if (remote == null || !state.IsFinite || (IsHost && !clientPresent)) return;
            if (IsHost)
            {
                if (!AcceptClientMove(state)) return;
                state.Activity = TrustedActivity(state.Activity);
            }
            remote.Push(state.SentAt, new Vector2(state.X, state.Y), new Vector2(state.DirX, state.DirY), state.Activity);
        });

        // --- 호스트: 상대 이동 검증 ---

        private void CreateMovementCheck()
        {
            KitchenSettings s = Game.Settings;
            clientMovement = new MovementVerifier(new MovementLimits(s.playerSpeed, s.moveSpeedTolerance, s.moveSlack,
                s.moveClockTolerance, s.moveClockRecovery, s.moveAreaMin.x, s.moveAreaMin.y, s.moveAreaMax.x, s.moveAreaMax.y));
            clientViolations = new ViolationCounter(s.moveViolationLimit, s.moveViolationWindow);
        }

        // 호스트가 상대를 직접 놓은 자리에서 다시 잰다(판 시작, 재접속).
        private void ResetMovementCheck(Vector2 position)
        {
            clientMovement.Reset(position.x, position.y, Time.unscaledTimeAsDouble);
            clientViolations.Clear();
        }

        // 걸어서 갈 수 없는 위치는 화면에 그리지 않고 버린다. 호스트가 아는 상대 위치는 마지막으로 통과한 자리에 머문다.
        private bool AcceptClientMove(PlayerStateMessage state)
        {
            MoveVerdict verdict = clientMovement.Check(state.X, state.Y, state.SentAt, Time.unscaledTimeAsDouble);
            if (verdict == MoveVerdict.Accepted) return true;

            ReportClientViolation($"move {verdict}: ({state.X:F2}, {state.Y:F2}) from ({clientMovement.X:F2}, {clientMovement.Y:F2})");
            return false;
        }

        // 걷기와 서 있기는 상대가 정한다. 미니게임 중이라는 표시는 호스트가 그 미니게임을 열어 준 동안만 믿는다.
        private static PlayerActivity TrustedActivity(PlayerActivity claimed)
        {
            if (claimed == PlayerActivity.Idle || claimed == PlayerActivity.Moving) return claimed;
            bool known = Enum.IsDefined(typeof(PlayerActivity), claimed);
            return known && Game.Rules.HasSession(ClientPlayerId) ? claimed : PlayerActivity.Idle;
        }

        private Vector2 ClientPosition => new Vector2(clientMovement.X, clientMovement.Y);
        private float ClientReach => Game.Settings.interactRange + Game.Settings.interactRangeTolerance;

        // 판이 시작되기 전(검증기가 없을 때)의 요청은 닿지 않는 것으로 본다.
        private bool ClientReachesStation(StationId station)
        {
            if (clientMovement == null) return false;
            if (InteractionReach.ReachesStation(station, ClientPosition, ClientReach)) return true;
            ReportClientViolation($"interact {station} too far from ({clientMovement.X:F2}, {clientMovement.Y:F2})");
            return false;
        }

        // 되돌리기(Esc)는 원래 멀리서도 할 수 있는 동작이라 거리를 보지 않는다.
        private bool ClientReachesSpot(ItemRequestMode mode, ItemSpot spot, CarryItem storageItem)
        {
            if (mode == ItemRequestMode.PutBack) return true;
            if (clientMovement == null) return false;
            ItemSpot target = mode == ItemRequestMode.Storage ? ItemSpot.Storage : spot;
            if (InteractionReach.ReachesSpot(target, storageItem, ClientPosition, ClientReach)) return true;
            ReportClientViolation($"item {mode} {target} too far from ({clientMovement.X:F2}, {clientMovement.Y:F2})");
            return false;
        }

        // 한 번의 위반은 지연 탓일 수 있어 기록만 남기고, 짧은 시간에 몰리면 비정상 접근으로 양쪽에 알린다.
        private void ReportClientViolation(string detail)
        {
            Debug.LogWarning("[Verify] PLAYER 2 " + detail, this);
            if (clientViolations.Record(Time.unscaledTimeAsDouble)) RaiseAlert(AlertKind.AbnormalAccess);
        }

        private void OnReliableMessage(byte[] payload) => HandleMessage(payload, (type, reader) =>
        {
            if (session.Mode == SessionMode.Host) DispatchOnHost(type, reader);
            else DispatchOnClient(type, reader);
        });

        // 메시지 하나의 처리 실패가 위로 빠져나가면 같은 프레임에 받은 다음 메시지들의 전달까지 멈춘다.
        // 여기서 막고 기록만 남긴다. 클라이언트 상태가 어긋나도 다음 전체 스냅샷이 바로잡는다.
        private void HandleMessage(byte[] payload, Action<NetMessageType, BinaryReader> handler)
        {
            try
            {
                using (var reader = new BinaryReader(new MemoryStream(payload)))
                    handler((NetMessageType)reader.ReadByte(), reader);
            }
            catch (Exception e) when (e is EndOfStreamException || e is IOException)
            {
                Debug.LogWarning($"[Network] 잘못된 패킷을 버렸습니다: {e.Message}", this);
                // 전송 계층이 패킷 손상을 걸러 주므로, 형식이 깨진 패킷은 상대가 만든 것이다.
                // 판정 원본인 호스트만 의심하고, 비정상 접근은 양쪽에 알린다.
                if (IsHost) RaiseAlert(AlertKind.AbnormalAccess);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }

        private void DispatchOnHost(NetMessageType type, BinaryReader reader)
        {
            switch (type)
            {
                case NetMessageType.ClientReady:
                    if (hostMatchStarted) ResumeClient();
                    else StartHostMatch();
                    break;
                case NetMessageType.InteractRequest:
                    int requestId = reader.ReadInt32();
                    var station = (StationId)reader.ReadByte();
                    InteractOutcome outcome = ClientReachesStation(station)
                        ? RunRule(() => Game.Rules.Interact(ClientPlayerId, station), InteractOutcome.Reject)
                        : InteractOutcome.Reject(TooFarReason);

                    // 응답의 주문 번호와 바뀐 손을 클라이언트가 먼저 알도록 상태를 먼저 보낸다 (순서 보장 채널).
                    FlushSnapshot();
                    SendReliable(NetMessages.InteractResponse(requestId, outcome));
                    break;
                case NetMessageType.ItemRequest:
                    int itemRequestId = reader.ReadInt32();
                    var mode = (ItemRequestMode)reader.ReadByte();
                    var spot = (ItemSpot)reader.ReadByte();
                    CarryItem storageItem = NetMessages.ReadCarryItem(reader);
                    ItemOutcome itemOutcome = ClientReachesSpot(mode, spot, storageItem)
                        ? RunRule(() => RunItemRequest(mode, spot, storageItem), ItemOutcome.Reject)
                        : ItemOutcome.Reject(TooFarReason);

                    // 칸 그림이 손의 물건과 같은 순간에 바뀌도록 상태를 먼저 보낸다.
                    FlushSnapshot();
                    SendReliable(NetMessages.ItemResponse(itemRequestId, itemOutcome));
                    break;
                case NetMessageType.MiniGameDone:
                    int doneSession = reader.ReadInt32();
                    int stars = reader.ReadInt32();
                    int value = reader.ReadInt32();
                    MiniGameLog doneLog = MiniGameLogCodec.TryRead(reader);
                    SendVerified(Game.Rules.CompleteVerified(ClientPlayerId, doneSession, stars, value, doneLog));
                    break;
                case NetMessageType.MiniGameLeave:
                    int leaveSession = reader.ReadInt32();
                    int partial = reader.ReadInt32();
                    MiniGameLog leaveLog = MiniGameLogCodec.TryRead(reader);
                    SendVerified(Game.Rules.LeaveVerified(ClientPlayerId, leaveSession, partial, leaveLog));
                    break;
            }
        }

        // 클라이언트의 물건 요청. 손의 물건은 요청에 없고 규칙이 주방 상태에서 읽는다.
        private static ItemOutcome RunItemRequest(ItemRequestMode mode, ItemSpot spot, CarryItem storageItem)
        {
            switch (mode)
            {
                case ItemRequestMode.UseSpot: return Game.Rules.UseSpot(ClientPlayerId, spot);
                case ItemRequestMode.PutBack: return Game.Rules.ReturnItem(ClientPlayerId);
                case ItemRequestMode.Storage: return Game.Rules.UseStorage(ClientPlayerId, storageItem);
                default: return ItemOutcome.Reject(UnknownRequestReason);
            }
        }

        // 클라이언트 요청의 규칙 판정. 예외로 끝나도 응답은 보내야 클라이언트가 기다리며 잠기지 않으므로 거절로 바꾼다.
        // 도중에 바뀐 주방 상태는 이어서 보내는 스냅샷이 클라이언트에 전한다.
        private T RunRule<T>(Func<T> rule, Func<string, T> reject)
        {
            try
            {
                return rule();
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                return reject(RuleFailedReason);
            }
        }

        // 클라이언트: 호스트가 정해 준 자리와 남은 시간으로 판에 들어간다. 손의 물건은 먼저 받은 스냅샷에 있다.
        // 판 도중 재접속도 같은 길이다.
        private void StartClientMatch(MatchStartMessage start)
        {
            bool valid = start.IsFinite;
            Vector2 position = valid ? new Vector2(start.X, start.Y) : clientStart;
            Vector2 hostPosition = valid ? new Vector2(start.HostX, start.HostY) : hostStart;

            clientCommands = new ClientCommands(peer, Game.Settings.requestTimeoutSeconds);
            session.MatchInProgress = true;
            SetCharacter(localPlayer, ClientCharacter);
            BeginLocalPlay(position);
            Game.StartMatch(clientCommands, false, valid ? start.TimeLeft : -1f);
            // 키네마틱 상대가 엉뚱한 자리에 생겼다가 움직이며 내 캐릭터를 밀지 않도록 호스트의 실제 자리에 만든다.
            SpawnRemote(hostPosition, HostCharacter);
            if (start.Rejoin) Game.Notify(RejoinedText);
        }

        // 검증한 결과를 상대에게 알린다. 교정이나 거부는 로그를 남기고 양쪽 메시지 HUD에 띄운다.
        private void SendVerified(CompletionReport report)
        {
            if (report.Verified)
            {
                if (report.IsFlagged) Debug.LogWarning("[Verify] " + report.Detail, this);
                else Debug.Log("[Verify] " + report.Detail, this);
            }
            if (report.IsFlagged) Game.Notify("PLAYER 2 " + report.Text);
            SendNotice(report.Text);

            if (report.Alert is AlertKind alert) RaiseAlert(alert);
        }

        // 호스트: 메시지 HUD 알림을 내 화면에 띄우고 상대에게도 보낸다.
        private void RaiseAlert(AlertKind kind)
        {
            Game.Alert(kind);
            SendReliable(NetMessages.Alert(kind));
        }

        private void SendNotice(string text)
        {
            FlushSnapshot();
            if (text != null) SendReliable(NetMessages.Notify(text));
        }

        private void DispatchOnClient(NetMessageType type, BinaryReader reader)
        {
            switch (type)
            {
                case NetMessageType.StateSnapshot:
                    Game.State.ApplySnapshot(NetMessages.ReadStateSnapshot(reader), Game.ResolveRecipe);
                    break;
                case NetMessageType.MatchStart:
                    if (clientCommands != null) break;   // 한 연결에 한 판이다
                    StartClientMatch(NetMessages.ReadMatchStart(reader));
                    break;
                case NetMessageType.InteractResponse:
                    int requestId = reader.ReadInt32();
                    clientCommands?.OnResponse(requestId, NetMessages.ReadInteractOutcome(reader));
                    break;
                case NetMessageType.ItemResponse:
                    int itemResponseId = reader.ReadInt32();
                    clientCommands?.OnItemResponse(itemResponseId, NetMessages.ReadItemOutcome(reader));
                    break;
                case NetMessageType.Notify:
                    Game.Notify(reader.ReadString());
                    break;
                case NetMessageType.Alert:
                    if (NetMessages.TryReadAlert(reader, out AlertKind alert)) Game.Alert(alert);
                    break;
                case NetMessageType.MatchEnd:
                    session.MatchFinished = true;
                    Game.ApplyMatchEnd(NetMessages.ReadMatchEnd(reader, Game.ResolveRecipe, Game.Settings.ToMatchGrades()));
                    break;
            }
        }
    }
}
