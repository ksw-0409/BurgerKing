using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;
using BurgerCoop.Network;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BurgerCoop.Tests
{
    // 플레이 모드에서 메인 메뉴부터 시작해 가짜 상대를 실제 TCP/UDP로 붙이고 전체 흐름을 확인한다.
    // 결과는 콘솔에 [E2E]로 남는다. 메뉴: Tools/Network Test
    public static class NetworkE2E
    {
        private const string Tag = "[E2E] ";
        private const double StepTimeout = 30.0;

        // 쌓기대에 재료 3종을 놓는다 (전달대를 거치는 과정은 KitchenRulesTests가 확인한다)
        private static void FillTray(KitchenState state)
        {
            foreach (var item in KitchenState.TrayItems) state.TryPlaceOnTray(item);
        }

        // 가짜 호스트의 시작 상태: 처음부터, 기본 시작 자리. 손의 물건은 스냅샷으로 간다
        private static readonly MatchStartMessage FakeStart = new MatchStartMessage
        {
            TimeLeft = -1f, X = 4f, Y = 0f, HostX = -4f, HostY = 0f,
        };

        private const int ClientPlayer = 1;

        // 손의 물건은 호스트 상태가 원본이다. 가짜 상대가 장소를 쓰기 전에 필요한 물건을 상태에 바로 쥐여 준다
        // (창고와 전달대를 거치는 과정은 KitchenRulesTests가 확인한다). 설거지는 접시 1장이다.
        private static void GiveClientItemFor(KitchenState state, StationId station)
        {
            CarryItem item = NeededItem(station);
            if (item != CarryItem.None) state.SetHeld(ClientPlayer, new ItemStack(item, 1), null);
        }

        private static CarryItem NeededItem(StationId station)
        {
            switch (station)
            {
                case StationId.Bun: return CarryItem.Bun;
                case StationId.Patty: return CarryItem.Meat;
                case StationId.Prep: return CarryItem.Veggie;
                case StationId.Dish: return CarryItem.DirtyPlate;
                case StationId.Serve: return CarryItem.Burger;
                default: return CarryItem.None;
            }
        }

        private static GameManager Game => GameManager.Instance;
        private static double Now => EditorApplication.timeSinceStartup;

        // 호스트가 상대 위치의 이동 속도와 상호작용 거리를 검증하므로, 가짜 상대는 걷는 속도로 장소까지 가서 요청한다.
        private static readonly Vector2 ClientStart = new Vector2(4f, 0f);

        private static Vector2 StationPosition(StationId station) =>
            Station.All.Find(each => each.Id == station).transform.position;

        // 가짜 상대의 위치. 목표까지 걷는 속도로 옮기며 0.05초마다 위치를 보낸다(벽은 무시한다. 호스트는 벽을 보지 않는다).
        private sealed class FakeWalker
        {
            private const float Speed = 5f;   // 실제 이동 속도(6.5)보다 느리게
            private const double Interval = 0.05;

            private double nextSend;
            public Vector2 Position;
            public Vector2 Goal;
            public PlayerActivity Activity = PlayerActivity.Moving;

            public FakeWalker(Vector2 start)
            {
                Position = start;
                Goal = start;
            }

            public bool Arrived => Position == Goal;

            // 프레임이 늦어도 한 번에 Interval만큼만 걸으므로 실제로는 Speed보다 느리게 간다.
            public void Pump(NetPeer peer)
            {
                if (Now < nextSend) return;
                nextSend = Now + Interval;
                Vector2 before = Position;
                Position = Vector2.MoveTowards(Position, Goal, Speed * (float)Interval);
                Vector2 direction = Position - before;
                peer.SendUnreliable(NetMessages.PlayerState(new PlayerStateMessage
                {
                    SentAt = (float)Now, X = Position.x, Y = Position.y, DirX = direction.x, DirY = direction.y, Activity = Activity,
                }), Now);
            }
        }

        // 장소까지 걸어간 뒤, 마지막 위치가 호스트에 닿을 때까지 조금 더 기다린다.
        private static IEnumerator WalkTo(FakeWalker walker, StationId station, Action pump)
        {
            walker.Goal = StationPosition(station);
            double until = Now + StepTimeout;
            while (!walker.Arrived && Now < until)
            {
                pump();
                yield return null;
            }
            yield return Wait(0.3, pump);
        }
        private static bool MatchRunning => Game != null && Game.MatchRunning;

        private static uint ContentHash =>
            AssetDatabase.LoadAssetAtPath<KitchenSettings>("Assets/Data/Kitchen/KitchenSettings.asset").ComputeContentHash();

        private static void Run(IEnumerator routine)
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning(Tag + "플레이 모드에서 실행하세요.");
                return;
            }

            // yield return Wait(...)처럼 중첩된 루틴을 끝까지 돌린 뒤 바깥 루틴으로 돌아간다.
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);

            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (!EditorApplication.isPlaying) stack.Clear();
                if (stack.Count == 0)
                {
                    EditorApplication.update -= tick;
                    return;
                }

                IEnumerator current = stack.Peek();
                if (!current.MoveNext()) stack.Pop();
                else if (current.Current is IEnumerator nested) stack.Push(nested);
            };
            EditorApplication.update += tick;
        }

        private static IEnumerator Wait(double seconds, Action everyFrame = null)
        {
            double until = Now + seconds;
            while (Now < until)
            {
                everyFrame?.Invoke();
                yield return null;
            }
        }

        private static GameObject Lobby() => GameObject.Find("NetworkLobby");

        private static Transform FindDeep(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static void Press(string button) =>
            FindDeep(Lobby(), button).GetComponent<Button>().onClick.Invoke();

        private static void PressMenu(string button) =>
            GameObject.Find(button).GetComponent<Button>().onClick.Invoke();

        // 메인 메뉴로 가서 2인 플레이 창을 연다.
        private static IEnumerator ToLobby()
        {
            NetworkSession.Instance?.Close();
            if (SceneManager.GetActiveScene().name != NetworkSession.MenuSceneName)
                SceneManager.LoadScene(NetworkSession.MenuSceneName);

            while (SceneManager.GetActiveScene().name != NetworkSession.MenuSceneName) yield return null;
            yield return null;
            if (Lobby() == null) PressMenu("TwoPlayerButton");
        }

        private static IEnumerator WaitForMatch(Action everyFrame = null)
        {
            double until = Now + StepTimeout;
            while (!MatchRunning && Now < until)
            {
                everyFrame?.Invoke();
                yield return null;
            }
        }

        private static string LobbyStatus()
        {
            var lobby = Lobby();
            return lobby != null ? FindDeep(lobby, "StatusText").GetComponent<Text>().text : "(lobby hidden)";
        }

        private static string Describe(KitchenState s) =>
            $"money={s.Money} clean={s.CleanPlates} dirty={s.DirtyPlates} tray={s.TrayFull} served={s.ServedCount} orders={s.Orders.Count}";

        private static void Compare(string label, KitchenState a, KitchenState b)
        {
            bool same = Describe(a) == Describe(b);
            Debug.Log($"{Tag}{(same ? "MATCH" : "MISMATCH")} {label}\n  a {Describe(a)}\n  b {Describe(b)}");
        }

        // --- 에디터가 호스트, 가짜 클라이언트가 주문 하나를 끝까지 처리한다 ---

        [MenuItem("Tools/Network Test/Host With Fake Client (lossy)")]
        public static void HostTestLossy() => HostTest(0.2f, 100);

        public static void HostTest(float loss, int delayMs) => Run(HostRoutine(loss, delayMs));

        private static IEnumerator HostRoutine(float loss, int delayMs)
        {
            yield return ToLobby();
            Press("HostButton");
            Debug.Log(Tag + "host lobby: " + LobbyStatus());
            NetworkSession.Instance.Peer.Transport.SimulatedLoss = loss;
            NetworkSession.Instance.Peer.Transport.SimulatedDelayMs = delayMs;

            var peer = NetPeer.Client(new UdpTransport(0) { SimulatedLoss = loss, SimulatedDelayMs = delayMs },
                ContentHash, new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort));
            var replica = new KitchenState(0, PricingRules.Default);

            bool started = false;
            bool hasResponse = false;
            InteractOutcome response = default;
            peer.Connected += () => peer.SendReliable(NetMessages.ClientReady());
            peer.Disconnected += reason => Debug.Log(Tag + "client disconnected: " + reason);
            peer.ReliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    switch ((NetMessageType)r.ReadByte())
                    {
                        case NetMessageType.StateSnapshot:
                            replica.ApplySnapshot(NetMessages.ReadStateSnapshot(r), Game.ResolveRecipe);
                            break;
                        case NetMessageType.MatchStart:
                            started = true;
                            break;
                        case NetMessageType.Notify:
                            Debug.Log(Tag + "notify to client: " + r.ReadString());
                            break;
                        case NetMessageType.InteractResponse:
                            r.ReadInt32();
                            response = NetMessages.ReadInteractOutcome(r);
                            hasResponse = true;
                            break;
                    }
                }
            };

            var walker = new FakeWalker(ClientStart);
            double deadline = Now + StepTimeout;
            Action pump = () =>
            {
                peer.Update(Now);
                if (started) walker.Pump(peer);
            };

            while (!started && Now < deadline)
            {
                pump();
                yield return null;
            }
            var net = UnityEngine.Object.FindFirstObjectByType<NetworkGame>();
            Debug.Log($"{Tag}started={started} replica orders={replica.Orders.Count} remote={(net.Remote != null)}");

            // 3번째 접속과 버전이 다른 접속은 거절되어야 한다.
            string fullReason = null, versionReason = null;
            var extra = NetPeer.Client(new UdpTransport(0), ContentHash, new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort));
            extra.Disconnected += reason => fullReason = reason;
            var wrong = NetPeer.Client(new UdpTransport(0), ContentHash + 1, new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort));
            wrong.Disconnected += reason => versionReason = reason;
            yield return Wait(1.5, () => { pump(); extra.Update(Now); wrong.Update(Now); });
            Debug.Log($"{Tag}third client: {fullReason}, other version: {versionReason}");
            extra.Dispose();
            wrong.Dispose();

            StationId[] plan = { StationId.Prep, StationId.Bun, StationId.Patty, StationId.Stack, StationId.Serve, StationId.Dish };
            int requestId = 0;
            foreach (var station in plan)
            {
                walker.Activity = PlayerActivity.Moving;
                yield return WalkTo(walker, station, pump);
                walker.Activity = station == StationId.Patty ? PlayerActivity.PlayingPatty : PlayerActivity.Idle;
                if (station == StationId.Stack) FillTray(Game.State);   // 쌓기 전에 번, 야채, 패티를 쌓기대에 놓는다
                GiveClientItemFor(Game.State, station);
                hasResponse = false;
                peer.SendReliable(NetMessages.InteractRequest(++requestId, station));
                deadline = Now + StepTimeout;
                while (!hasResponse && Now < deadline)
                {
                    pump();
                    yield return null;
                }

                bool orderKnown = response.OrderId == 0 || response.HasServe || replica.FindOrder(response.OrderId) != null;
                Debug.Log($"{Tag}{station} got={hasResponse} accepted={response.Accepted} reason={response.Reason} amount={response.Amount} orderInReplica={orderKnown}" +
                          (response.HasServe ? $" payout={response.Serve.Payout}" : ""));
                if (!response.Accepted) continue;

                if (station == StationId.Patty)
                {
                    // 활동 상태가 상대 화면까지 가는지 본다. 유실이 있어도 최신 상태 전송으로 도착해야 한다.
                    yield return Wait(1.0, pump);
                    Debug.Log($"{Tag}remote activity={net.Remote.GetComponent<PlayerAvatar>().Activity}");
                }
                if (station == StationId.Dish)
                {
                    Game.State.SetHeld(HostCommands.HostPlayerId, new ItemStack(CarryItem.DirtyPlate, 1), null);
                    Game.Commands.Interact(StationId.Dish, o => Debug.Log(Tag + "host at busy sink: " + o.Reason + " (expected SINK IN USE)"));
                    Game.State.SetHeld(HostCommands.HostPlayerId, ItemStack.Empty, null);
                }

                // 설거지 결과 값은 닦은 접시 수다. 테스트에서는 1장을 닦았다고 보낸다.
                int value = station == StationId.Dish ? 1 : response.Amount;
                if (response.SessionId != 0)
                {
                    // 호스트가 다시 계산할 정상 기록을 함께 보낸다. 기록의 플레이 시간보다 먼저 보내면 거부된다.
                    MiniGameLog log = HonestLog(station, response, out int stars, out float play);
                    yield return Wait(play + 0.1, pump);
                    peer.SendReliable(NetMessages.MiniGameDone(response.SessionId, stars, value, log));
                }
                yield return Wait(0.8, pump);
            }

            yield return Wait(2.0, pump);
            Compare("host vs client replica", Game.State, replica);
            Debug.Log($"{Tag}remote pos={net.Remote.transform.position:F2} sent={walker.Position:F2} body={net.Remote.GetComponent<Rigidbody2D>().bodyType} collider={net.Remote.GetComponent<Collider2D>().enabled}");

            peer.Dispose();
            Debug.Log(Tag + "client left (Bye)");
            yield return Wait(1.0);
            // 호스트는 메뉴로 나가지 않고 판을 이어 가야 한다.
            Debug.Log($"{Tag}after Bye: match={MatchRunning} lobby={(Lobby() != null)} remoteShown={net.Remote.gameObject.activeSelf} (expected True False False)");
            Debug.Log(Tag + "HOST TEST DONE");
        }

        // --- 가짜 클라이언트가 말없이 사라지면 호스트가 시간 초과로 시작 화면에 돌아가는지 ---

        [MenuItem("Tools/Network Test/Host Detects Silent Client")]
        public static void TimeoutTest() => Run(TimeoutRoutine());

        private static IEnumerator TimeoutRoutine()
        {
            yield return ToLobby();
            Press("HostButton");

            // 빈 방이어도 메뉴가 다른 접속은 받지 않아야 한다.
            string versionReason = null;
            var wrong = NetPeer.Client(new UdpTransport(0), ContentHash + 1, new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort));
            wrong.Disconnected += reason => versionReason = reason;
            yield return Wait(1.0, () => wrong.Update(Now));
            Debug.Log($"{Tag}other version: {versionReason} match={MatchRunning}");
            wrong.Dispose();

            var transport = new UdpTransport(0);
            var peer = NetPeer.Client(transport, ContentHash, new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort));
            peer.Connected += () => peer.SendReliable(NetMessages.ClientReady());
            yield return WaitForMatch(() => peer.Update(Now));
            yield return Wait(0.5, () => peer.Update(Now));
            Debug.Log($"{Tag}connected={peer.IsConnected} match={MatchRunning}");

            // 몸 충돌: 내 캐릭터가 상대(4, 0)를 향해 가면 반지름 합(0.8)만큼 앞에서 막혀야 한다.
            var player = GameObject.Find("Player");
            var body = player.GetComponent<Rigidbody2D>();
            player.GetComponent<PlayerMotor>().enabled = false;
            body.position = new Vector2(1.5f, 0f);
            body.linearVelocity = new Vector2(6.5f, 0f);
            yield return Wait(1.0, () => peer.Update(Now));
            Debug.Log($"{Tag}walked into remote: local x={body.position.x:F2} (expected about 3.20)");

            // 번을 들고 번 미니게임을 연 상태로 사라진다. 다시 들어오면 번을 든 채 그 자리 근처에 놓여야 한다.
            int sessionId = 0;
            peer.ReliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    if ((NetMessageType)r.ReadByte() != NetMessageType.InteractResponse) return;
                    r.ReadInt32();
                    sessionId = NetMessages.ReadInteractOutcome(r).SessionId;
                }
            };
            var walker = new FakeWalker(ClientStart);
            Action walk = () =>
            {
                peer.Update(Now);
                walker.Pump(peer);
            };
            yield return WalkTo(walker, StationId.Bun, walk);
            Game.State.SetHeld(ClientPlayer, new ItemStack(CarryItem.Bun, 1), new[] { ItemSpot.Storage });
            peer.SendReliable(NetMessages.InteractRequest(1, StationId.Bun));
            yield return Wait(1.0, walk);
            Debug.Log($"{Tag}client bun session={sessionId} clientHand={Game.State.HeldOf(ClientPlayer).Item} (expected None: 미니게임이 열리며 번을 썼다)");

            // 말없이 사라짐: Bye 없이 UDP를 닫고 더 이상 갱신하지 않는다. TCP 하트비트가 끊겨 5초 뒤 끊김이 되어야 한다.
            // (TCP 소켓까지 닫으면 운영체제가 바로 알려 주므로 시간 초과 경로를 확인할 수 없다.)
            var net = UnityEngine.Object.FindFirstObjectByType<NetworkGame>();
            string leftText = null;
            Action<string> watch = text => { if (text.Contains("LEFT")) leftText = text; };
            Game.Message += watch;
            transport.Dispose();
            double lost = Now;
            while (Now - lost < 8.0 && leftText == null) yield return null;
            Debug.Log($"{Tag}host noticed after {Now - lost:F1}s text={leftText} match={MatchRunning} lobby={(Lobby() != null)} remoteShown={net.Remote.gameObject.activeSelf}");
            peer.Dispose();

            // 호스트는 혼자서도 상호작용할 수 있고, 풀린 번 선점을 다시 잡을 수 있어야 한다.
            InteractOutcome hostBun = default;
            Game.State.SetHeld(HostCommands.HostPlayerId, new ItemStack(CarryItem.Bun, 1), null);
            Game.Commands.Interact(StationId.Bun, o => hostBun = o);
            Debug.Log($"{Tag}host bun after client left: accepted={hostBun.Accepted} reason={hostBun.Reason}");
            if (hostBun.SessionId != 0) Game.Commands.SubmitLeave(hostBun.SessionId, 0);

            // 같은 방에 다시 접속한다. 시작 상태에 번과 마지막 자리, 남은 시간이 실려 와야 한다.
            string rejoinedText = null;
            Action<string> watchRejoin = text => { if (text.Contains("REJOINED")) rejoinedText = text; };
            Game.Message += watchRejoin;
            bool gotStart = false;
            MatchStartMessage start = default;
            var rejoinReplica = new KitchenState(0, PricingRules.Default);
            var again = NetPeer.Client(new UdpTransport(0), ContentHash, new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort));
            again.Connected += () => again.SendReliable(NetMessages.ClientReady());
            again.ReliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    var type = (NetMessageType)r.ReadByte();
                    if (type == NetMessageType.StateSnapshot) rejoinReplica.ApplySnapshot(NetMessages.ReadStateSnapshot(r), Game.ResolveRecipe);
                    if (type != NetMessageType.MatchStart) return;
                    start = NetMessages.ReadMatchStart(r);
                    gotStart = true;
                }
            };
            double rejoinDeadline = Now + StepTimeout;
            while (!gotStart && Now < rejoinDeadline)
            {
                again.Update(Now);
                yield return null;
            }
            yield return Wait(0.3, () => again.Update(Now));
            Debug.Log($"{Tag}rejoin: got={gotStart} rejoin={start.Rejoin} held={rejoinReplica.HeldOf(ClientPlayer).Item}x{rejoinReplica.HeldOf(ClientPlayer).Count} (expected Bunx1) pos=({start.X:F2},{start.Y:F2}) timeLeft={start.TimeLeft:F1} hostTime={Game.TimeLeft:F1} notify={rejoinedText} remoteShown={net.Remote.gameObject.activeSelf}");
            Game.Message -= watch;
            Game.Message -= watchRejoin;
            again.Dispose();
            yield return ToLobby();

            // 혼자 하기: 소켓 없이 호스트 명령으로 바로 시작해야 한다.
            PressMenu("SinglePlayerButton");
            yield return WaitForMatch();
            var soloPlayer = GameObject.Find("Player");
            Debug.Log($"{Tag}solo: match={MatchRunning} commands={Game.Commands?.GetType().Name} orders={Game.State.Orders.Count} pos={soloPlayer.transform.position:F2} locked={soloPlayer.GetComponent<PlayerAvatar>().MovementLocked} lobbyActive={Lobby() != null}");
            Debug.Log(Tag + "TIMEOUT TEST DONE");
        }

        // --- 잘못된 패킷과 메시지를 받아도 호스트가 연결과 판을 유지하는지 ---

        [MenuItem("Tools/Network Test/Host Survives Bad Messages")]
        public static void BadMessageTest() => Run(BadMessageRoutine());

        private static IEnumerator BadMessageRoutine()
        {
            yield return ToLobby();
            Press("HostButton");

            var hostAddress = new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort);
            var transport = new UdpTransport(0);
            var peer = NetPeer.Client(transport, ContentHash, hostAddress);

            var responses = new Dictionary<int, InteractOutcome>();
            peer.ReliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    if ((NetMessageType)r.ReadByte() != NetMessageType.InteractResponse) return;
                    int id = r.ReadInt32();
                    responses[id] = NetMessages.ReadInteractOutcome(r);
                }
            };
            Action pump = () => peer.Update(Now);
            peer.Connected += () => peer.SendReliable(NetMessages.ClientReady());
            yield return WaitForMatch(pump);
            yield return Wait(0.5, pump);
            var net = UnityEngine.Object.FindFirstObjectByType<NetworkGame>();
            int ordersBefore = Game.State.Orders.Count;

            // 소켓 수준: 다른 프로그램의 패킷, 잘린 패킷
            transport.Send(new byte[] { 1, 2, 3 }, hostAddress);
            transport.Send(new byte[64], hostAddress);

            // 메시지 수준: 내용이 잘림, 없는 종류, 빈 메시지, 없는 세션, 없는 장소
            peer.SendReliable(new[] { (byte)NetMessageType.InteractRequest, (byte)1 });
            peer.SendReliable(new byte[] { 200 });
            peer.SendReliable(new byte[0]);
            peer.SendReliable(NetMessages.MiniGameDone(12345, 3, 3, null));
            peer.SendReliable(NetMessages.InteractRequest(1, (StationId)250));

            // 상태를 바꾸는 메시지를 비신뢰성 채널로 보내면 무시해야 한다.
            peer.SendUnreliable(NetMessages.InteractRequest(2, StationId.Serve), Now);

            // 위치가 NaN이면 버리고, 다음 정상 위치는 적용해야 한다.
            peer.SendUnreliable(NetMessages.PlayerState(new PlayerStateMessage { SentAt = (float)Now, X = float.NaN, Y = float.PositiveInfinity }), Now);
            peer.SendUnreliable(NetMessages.PlayerState(new PlayerStateMessage { SentAt = (float)Now, X = 3f, Y = 1f }), Now);

            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}remote pos after NaN={net.Remote.transform.position:F2} (expected 3.00, 1.00)");

            // 순간이동한 위치와 주방 밖 위치는 버리고, 걸어서 갈 수 없는 곳의 장소 요청은 거리로 거절해야 한다.
            peer.SendUnreliable(NetMessages.PlayerState(new PlayerStateMessage { SentAt = (float)Now, X = -8f, Y = 1f }), Now);
            peer.SendUnreliable(NetMessages.PlayerState(new PlayerStateMessage { SentAt = (float)Now + 0.05f, X = 3f, Y = 50f }), Now);
            Vector2 serve = StationPosition(StationId.Serve);
            bool serveFar = Vector2.Distance(serve, new Vector2(3f, 1f)) > Game.Settings.interactRange + Game.Settings.interactRangeTolerance;
            peer.SendReliable(NetMessages.InteractRequest(4, StationId.Serve));
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}remote pos after teleport={net.Remote.transform.position:F2} (expected 3.00, 1.00)");
            Debug.Log($"{Tag}far request: {(responses.TryGetValue(4, out var far) ? far.Reason : "(no response)")} (expected TOO FAR AWAY when far={serveFar})");
            Debug.Log($"{Tag}unknown station: {(responses.TryGetValue(1, out var unknown) ? unknown.Reason : "(no response)")}");
            Debug.Log($"{Tag}unreliable request ignored: {!responses.ContainsKey(2) && Game.State.Orders.Count == ordersBefore}");

            // 그 뒤로도 정상 요청이 처리되어야 한다. 순서 보장 채널이 막히지 않았다는 뜻이다.
            peer.SendReliable(NetMessages.InteractRequest(3, StationId.Serve));
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}valid request after bad ones: answered={responses.ContainsKey(3)} connected={peer.IsConnected} rtt={peer.SmoothedRtt * 1000.0:F1}ms");

            peer.Dispose();
            yield return Wait(1.0);
            // 판 도중 상대가 나가면 호스트는 판을 이어 간다.
            Debug.Log($"{Tag}after leaving: lobby={(Lobby() != null)} match={MatchRunning} (expected False True)");

            // 호스트가 게임 씬을 불러오는 중에(판 시작 전) 상대가 나가면 메뉴로 돌아와야 한다.
            yield return ToLobby();
            Press("HostButton");
            var canceled = NetPeer.Client(new UdpTransport(0), ContentHash, hostAddress);
            canceled.Update(Now);
            yield return Wait(0.05, () => canceled.Update(Now));
            canceled.Dispose();
            double canceledAt = Now;
            yield return null;
            while (Now - canceledAt < 6.0 && !(Lobby() != null && LobbyStatus() == "OTHER PLAYER LEFT")) yield return null;
            Debug.Log($"{Tag}canceled join: back in {Now - canceledAt:F2}s status={LobbyStatus()} match={MatchRunning}");
            Debug.Log(Tag + "BAD MESSAGE TEST DONE");
        }

        // 가짜 클라이언트가 보낼 정상 입력 기록. 호스트 에디터에 있는 미니게임 프리팹 설정으로 만든다.
        private static MiniGameLog HonestLog(StationId station, InteractOutcome response, out int stars, out float play)
        {
            const float pushInterval = 0.05f;
            const float chopInterval = 0.05f;
            stars = 3;
            switch (station)
            {
                case StationId.Bun:
                    play = HonestLogs.BunCenterTime(Game.BunPrefab.GetComponent<BunMiniGame>().Settings.markerSpeed);
                    return HonestLogs.Bun(play);
                case StationId.Patty:
                    var p = Game.PattyPrefab.GetComponent<PattyMiniGame>().Settings;
                    int rounds = PattyDonenessInfo.Rounds(Game.State.FindOrder(response.OrderId).Info.Doneness);
                    var patty = HonestLogs.PattyCenters(new PattyGrillLogic(rounds, p.baseAngularSpeed, p.speedMultiplierPerRound,
                        p.zoneHalfWidth, p.perfectHalfWidth, p.minZoneStartAngle, p.endMargin, response.Seed), out stars);
                    play = 0f;
                    foreach (float t in patty.PressTimes) play += t;
                    return patty;
                case StationId.Stack:
                    var pushes = new List<IngredientType>(Game.State.FindOrder(response.OrderId).Recipe) { IngredientType.TopBun };
                    play = pushes.Count * pushInterval;
                    return HonestLogs.Stack(pushInterval, pushes.ToArray());
                case StationId.Dish:
                    var d = Game.DishPrefab.GetComponent<DishWashMiniGame>().Settings;
                    stars = 0;
                    var dish = HonestLogs.DishFull(1, d.WorkPerPlate, d.maxStepPerFrame);
                    play = dish.PlaySeconds;
                    return dish;
                case StationId.Prep:
                    int chops = Game.PrepPrefab.GetComponent<PrepChopMiniGame>().Settings.pressesPerServing;
                    stars = 0;
                    play = chops * chopInterval;
                    return HonestLogs.Prep(chops, chopInterval);
                default:
                    play = 0f;
                    return null;
            }
        }

        // --- 변조한 결과를 보내는 클라이언트: 호스트가 교정하거나 거부해야 한다 ---

        [MenuItem("Tools/Network Test/Host Catches Tampered Results")]
        public static void TamperTest() => Run(TamperRoutine());

        private static IEnumerator TamperRoutine()
        {
            yield return ToLobby();
            Press("HostButton");

            var peer = NetPeer.Client(new UdpTransport(0), ContentHash, new IPEndPoint(IPAddress.Loopback, NetPeer.DefaultPort));
            var notices = new List<string>();
            var clientAlerts = new List<AlertKind>();
            InteractOutcome response = default;
            bool hasResponse = false;
            peer.ReliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    switch ((NetMessageType)r.ReadByte())
                    {
                        case NetMessageType.InteractResponse:
                            r.ReadInt32();
                            response = NetMessages.ReadInteractOutcome(r);
                            hasResponse = true;
                            break;
                        case NetMessageType.Notify:
                            notices.Add(r.ReadString());
                            break;
                        case NetMessageType.Alert:
                            if (NetMessages.TryReadAlert(r, out AlertKind alert)) clientAlerts.Add(alert);
                            break;
                    }
                }
            };
            Action pump = () => peer.Update(Now);
            peer.Connected += () => peer.SendReliable(NetMessages.ClientReady());
            yield return WaitForMatch(pump);
            yield return Wait(0.5, pump);

            var hostAlerts = new List<AlertKind>();
            Action<AlertKind> recordHostAlert = hostAlerts.Add;
            Game.AlertRaised += recordHostAlert;
            string Alerts() => $"host={Last(hostAlerts)} client={Last(clientAlerts)}";

            int requestId = 0;
            var walker = new FakeWalker(ClientStart);
            Action walkAndPump = () =>
            {
                pump();
                walker.Pump(peer);
            };
            IEnumerator Request(StationId station)
            {
                yield return WalkTo(walker, station, walkAndPump);
                hasResponse = false;
                GiveClientItemFor(Game.State, station);
                peer.SendReliable(NetMessages.InteractRequest(++requestId, station));
                double until = Now + StepTimeout;
                while (!hasResponse && Now < until)
                {
                    pump();
                    yield return null;
                }
            }

            string LastNotice() => notices.Count > 0 ? notices[notices.Count - 1] : "(none)";
            Order order = Game.State.Orders[0];
            float bunSpeed = Game.BunPrefab.GetComponent<BunMiniGame>().Settings.markerSpeed;

            // 1) 기록은 1별인데 3별이라고 주장 -> 교정
            yield return Request(StationId.Bun);
            float oneStar = 0.35f / bunSpeed;
            yield return Wait(oneStar + 0.2, pump);
            peer.SendReliable(NetMessages.MiniGameDone(response.SessionId, 3, 0, HonestLogs.Bun(oneStar)));
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}inflated bun: notice='{LastNotice()}' hostBunStars={order.StarsOf(OrderStep.Bun)} (expected RESULT CORRECTED, 1)");
            Debug.Log($"{Tag}inflated bun alerts: {Alerts()} (expected AbnormalAccess on both)");

            // 2) 패티를 받자마자, 실제로 흐른 시간보다 긴 플레이 기록을 보냄 -> 거부, 선점 해제
            yield return Request(StationId.Patty);
            var slow = new PattyLog();
            for (int i = 0; i < PattyDonenessInfo.Rounds(order.Info.Doneness); i++) slow.PressTimes.Add(0.7f);   // 라운드마다 바늘이 한 바퀴 돌기 전
            peer.SendReliable(NetMessages.MiniGameDone(response.SessionId, 3, 0, slow));
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}too fast patty: notice='{LastNotice()}' done={order.IsDone(OrderStep.Patty)} claimed={order.IsClaimed(OrderStep.Patty)} (expected RESULT REJECTED, False, False)");
            Debug.Log($"{Tag}too fast patty alerts: {Alerts()} (expected MiniGameError on both)");

            // 3) 기록 없이 손질 결과만 보냄 -> 거부, 도마가 풀려 다시 쓸 수 있음
            yield return Request(StationId.Prep);
            yield return Wait(0.5, pump);
            peer.SendReliable(NetMessages.MiniGameDone(response.SessionId, 0, 1, null));
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}prep without log: notice='{LastNotice()}' veggies={Game.State.OutputOf(StationId.Prep)} (expected RESULT REJECTED, None)");
            Debug.Log($"{Tag}prep without log alerts: {Alerts()} (expected MiniGameError on both)");

            // 4) 정상 기록은 그대로 적용
            yield return Request(StationId.Prep);
            MiniGameLog prep = HonestLog(StationId.Prep, response, out _, out float play);
            yield return Wait(play + 0.1, pump);
            peer.SendReliable(NetMessages.MiniGameDone(response.SessionId, 0, 1, prep));
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}honest prep: accepted={response.Accepted} notice='{LastNotice()}' veggies={Game.State.OutputOf(StationId.Prep)} (expected True, CHOPPED VEGGIES, ChoppedVeggie)");
            int alertsBeforeMalformed = hostAlerts.Count;

            // 5) 형식이 깨진 패킷 (요청 번호도 다 안 들어 있는 짧은 요청) -> 호스트가 비정상 접근으로 알림
            peer.SendReliable(new[] { (byte)NetMessageType.ItemRequest, (byte)1 });
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}malformed packet alerts: {Alerts()} newHostAlerts={hostAlerts.Count - alertsBeforeMalformed} (expected AbnormalAccess on both, 1)");

            // 6) 클라이언트가 나감 -> 호스트에 연결 끊김 알림
            peer.Dispose();
            yield return Wait(1.0);
            Debug.Log($"{Tag}client left alert: host={Last(hostAlerts)} (expected PlayerDisconnected)");
            Game.AlertRaised -= recordHostAlert;
            Debug.Log(Tag + "TAMPER TEST DONE");
        }

        private static string Last(List<AlertKind> alerts) => alerts.Count > 0 ? alerts[alerts.Count - 1].ToString() : "(none)";

        // --- 클라이언트가 미니게임을 하는 중에 호스트가 말없이 사라지는 경우 ---

        [MenuItem("Tools/Network Test/Host Vanishes During Mini-Game")]
        public static void VanishTest() => Run(VanishRoutine());

        private static IEnumerator VanishRoutine()
        {
            yield return ToLobby();

            // 잘못된 주소 입력은 소켓을 열기 전에 거절해야 한다.
            var input = Lobby().GetComponentInChildren<InputField>();
            foreach (string address in new[] { "1", "::1", "abc", "" })
            {
                input.text = address;
                Press("JoinButton");
                Debug.Log($"{Tag}address '{address}': {LobbyStatus()}");
            }
            input.text = "127.0.0.1";

            var state = new KitchenState(4, PricingRules.Default);
            var rules = new KitchenRules(state);
            var transport = new UdpTransport(NetPeer.DefaultPort);
            var peer = NetPeer.Host(transport, ContentHash);
            peer.ReliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    var type = (NetMessageType)r.ReadByte();
                    if (type == NetMessageType.ClientReady)
                    {
                        state.TryAddOrder(Game.ResolveRecipe(0), out _);
                        GiveClientItemFor(state, StationId.Bun);   // 번 자르기는 번을 들고 있어야 한다
                        peer.SendReliable(NetMessages.StateSnapshot(state.CreateSnapshot()));
                        peer.SendReliable(NetMessages.MatchStart(FakeStart));
                        return;
                    }
                    if (type != NetMessageType.InteractRequest) return;
                    int id = r.ReadInt32();
                    var outcome = rules.Interact(1, (StationId)r.ReadByte());
                    peer.SendReliable(NetMessages.StateSnapshot(state.CreateSnapshot()));
                    peer.SendReliable(NetMessages.InteractResponse(id, outcome));
                }
            };
            Action pump = () => peer.Update(Now);

            Press("JoinButton");
            double deadline = Now + StepTimeout;
            while (!MatchRunning && Now < deadline)
            {
                pump();
                yield return null;
            }

            Station Find(StationId id)
            {
                foreach (var s in Station.All) if (s.Id == id) return s;
                return null;
            }

            var avatar = GameObject.Find("Player").GetComponent<PlayerAvatar>();
            yield return Wait(0.5, pump);
            Debug.Log($"{Tag}client hand from snapshot={avatar.Held} (expected Bun)");
            Find(StationId.Bun).Interact(avatar);
            while (!Game.Session.IsPlaying && Now < deadline)
            {
                pump();
                yield return null;
            }
            yield return Wait(0.3, pump);
            Debug.Log($"{Tag}mini-game open={Game.Session.IsPlaying} locked={avatar.MovementLocked}");

            // 말없이 사라짐: Bye 없이 UDP를 닫고 더 이상 갱신하지 않는다. TCP 하트비트가 끊겨 5초 뒤 끊김이 되어야 한다.
            transport.Dispose();
            double lost = Now;
            bool warned = false;
            Action<string> watch = text => warned |= text.Contains("UNSTABLE");
            Game.Message += watch;
            yield return null;
            while (Now - lost < 8.0 && Lobby() == null) yield return null;
            yield return null;
            Debug.Log($"{Tag}lobby back after {Now - lost:F1}s status={LobbyStatus()} warnedUnstable={warned} match={MatchRunning}");
            peer.Dispose();   // 가짜 호스트의 TCP 포트를 돌려준다. 다음 테스트가 같은 포트로 호스트를 열 수 있게 한다

            // 다시 시작해도 이전 판의 흔적 없이 동작해야 한다.
            PressMenu("SinglePlayerButton");
            yield return WaitForMatch();
            var player = GameObject.Find("Player").GetComponent<PlayerAvatar>();
            Debug.Log($"{Tag}solo after drop: match={MatchRunning} locked={player.MovementLocked} orders={Game.State.Orders.Count}");
            Debug.Log(Tag + "VANISH TEST DONE");
        }

        // --- 에디터가 클라이언트, 가짜 호스트가 규칙을 실행한다. 실제 장소와 미니게임을 연다 ---

        [MenuItem("Tools/Network Test/Client With Fake Host (lossy)")]
        public static void ClientTestLossy() => ClientTest(0.2f, 100);

        public static void ClientTest(float loss, int delayMs) => Run(ClientRoutine(loss, delayMs));

        private static IEnumerator ClientRoutine(float loss, int delayMs)
        {
            var state = new KitchenState(4, PricingRules.Default);
            var rules = new KitchenRules(state);
            var peer = NetPeer.Host(new UdpTransport(NetPeer.DefaultPort) { SimulatedLoss = loss, SimulatedDelayMs = delayMs }, ContentHash);
            Vector2 remotePosition = Vector2.zero;
            PlayerActivity remoteActivity = PlayerActivity.Idle;

            Action sendSnapshot = () => peer.SendReliable(NetMessages.StateSnapshot(state.CreateSnapshot()));
            peer.Disconnected += reason => Debug.Log(Tag + "fake host disconnected: " + reason);
            peer.UnreliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    r.ReadByte();
                    var m = NetMessages.ReadPlayerState(r);
                    remotePosition = new Vector2(m.X, m.Y);
                    remoteActivity = m.Activity;
                }
            };
            peer.ReliableReceived += payload =>
            {
                using (var r = new BinaryReader(new MemoryStream(payload)))
                {
                    var type = (NetMessageType)r.ReadByte();
                    if (type == NetMessageType.ClientReady)
                    {
                        state.TryAddOrder(Game.ResolveRecipe(0), out _);
                        GiveClientItemFor(state, StationId.Bun);   // 번 자르기는 번을 들고 있어야 한다
                        sendSnapshot();
                        peer.SendReliable(NetMessages.MatchStart(FakeStart));
                    }
                    else if (type == NetMessageType.InteractRequest)
                    {
                        int id = r.ReadInt32();
                        var outcome = rules.Interact(1, (StationId)r.ReadByte());
                        sendSnapshot();
                        peer.SendReliable(NetMessages.InteractResponse(id, outcome));
                    }
                    else if (type == NetMessageType.MiniGameDone)
                    {
                        int session = r.ReadInt32();
                        int stars = r.ReadInt32();
                        int value = r.ReadInt32();
                        Debug.Log($"{Tag}host received result session={session} stars={stars} value={value}");
                        string text = rules.Complete(1, session, stars, value);
                        sendSnapshot();
                        if (text != null) peer.SendReliable(NetMessages.Notify(text));
                    }
                }
            };
            Action pump = () => peer.Update(Now);

            yield return ToLobby();
            Press("JoinButton");
            Debug.Log(Tag + "client lobby: " + LobbyStatus());
            NetworkSession.Instance.Peer.Transport.SimulatedLoss = loss;
            NetworkSession.Instance.Peer.Transport.SimulatedDelayMs = delayMs;

            double deadline = Now + StepTimeout;
            while (!MatchRunning && Now < deadline)
            {
                pump();
                yield return null;
            }

            var net = UnityEngine.Object.FindFirstObjectByType<NetworkGame>();
            var player = GameObject.Find("Player");
            var avatar = player.GetComponent<PlayerAvatar>();
            Debug.Log($"{Tag}match={MatchRunning} commands={Game.Commands?.GetType().Name} start={player.transform.position:F2} remote={(net.Remote != null)} lobbyActive={Lobby() != null}");

            Station Find(StationId id)
            {
                foreach (var s in Station.All) if (s.Id == id) return s;
                return null;
            }

            // 1) 주문은 호스트가 시작할 때 만들어 스냅샷으로 와 있어야 한다.
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}orders at start: {Describe(Game.State)}");

            // 2) 실제 번 미니게임: 입력 없이 시간 초과로 끝나고 결과가 신뢰성 전송으로 호스트에 가야 한다.
            Debug.Log($"{Tag}client hand from snapshot={avatar.Held} (expected Bun)");
            Find(StationId.Bun).Interact(avatar);
            deadline = Now + StepTimeout;
            while (!Game.Session.IsPlaying && Now < deadline)
            {
                pump();
                yield return null;
            }
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}bun open={Game.Session.IsPlaying} activity={avatar.Activity} locked={avatar.MovementLocked} hostSeesActivity={remoteActivity}");
            while (Game.Session.IsPlaying && Now < deadline)
            {
                pump();
                yield return null;
            }
            yield return Wait(1.5, pump);
            Debug.Log($"{Tag}bun closed activity={avatar.Activity} hostSeesActivity={remoteActivity} hostBunStars={state.Orders[0].StarsOf(OrderStep.Bun)} replicaBunStars={Game.State.Orders[0].StarsOf(OrderStep.Bun)}");

            // 3) 나머지는 명령 경로로 진행한다.
            foreach (var station in new[] { StationId.Patty, StationId.Stack, StationId.Serve, StationId.Dish, StationId.Prep })
            {
                InteractOutcome outcome = default;
                bool got = false;
                if (station == StationId.Stack) FillTray(state);
                GiveClientItemFor(state, station);
                sendSnapshot();
                Game.Commands.Interact(station, o => { outcome = o; got = true; });
                deadline = Now + StepTimeout;
                while (!got && Now < deadline)
                {
                    pump();
                    yield return null;
                }
                Debug.Log($"{Tag}{station} got={got} accepted={outcome.Accepted} reason={outcome.Reason} amount={outcome.Amount}" + (outcome.HasServe ? $" serve={outcome.Serve.Name} payout={outcome.Serve.Payout}" : ""));
                if (outcome.SessionId != 0)
                    Game.Commands.SubmitResult(outcome.SessionId, new MiniGameResult(MiniGameType.None, 3, 1f, outcome.Amount));
                yield return Wait(0.8, pump);
            }

            // 복사본은 직접 명령을 실행하지 않고, 호스트에서 받은 상태와 같아야 한다.
            yield return Wait(2.0, pump);
            Compare("fake host vs editor client", state, Game.State);

            player.GetComponent<Rigidbody2D>().position = new Vector2(5f, -1f);
            yield return Wait(1.0, pump);
            Debug.Log($"{Tag}moved client to (5,-1): host received {remotePosition:F2}");

            peer.Dispose();
            yield return Wait(1.0);
            Debug.Log($"{Tag}host left, lobby status: {LobbyStatus()} match={MatchRunning}");
            Debug.Log(Tag + "CLIENT TEST DONE");
        }
    }
}
