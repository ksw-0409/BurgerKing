# 2인 협동 네트워크 구조

> 2026-11-04 구현 기준, 2026-11-20 전송 계층 변경(신뢰성은 TCP, 위치는 UDP). 처음 구상(2026-10-25)의 NGO/Relay 추천은 직접 만든 리슨서버로 대체했다. 작업 내역은 [Docs/WorkLogs/README_KSW.md](Docs/WorkLogs/README_KSW.md) 참고.

## 요약

- 한 플레이어의 컴퓨터가 서버를 겸한다(리슨서버). 꼭 도착해야 하는 것(접속 절차, 요청, 응답, 스냅샷, 알림, 하트비트)은 TCP로, 최신 값만 의미 있는 위치 동기화는 UDP로 보낸다.
- **호스트 권한 + 미니게임은 각자 플레이, 호스트가 재현 검증.** 미니게임은 내 컴퓨터에서 돌리고 결과와 입력 기록을 보낸다. 호스트는 같은 Logic으로 다시 계산해 판정하고(아래 "미니게임 결과 재현 검증"), 주방 상태의 원본을 갖는다.
- 결정론적 락스텝이 아니다. 락스텝은 입력을 교환해 양쪽이 같은 계산을 하는 방식이고, 여기서는 결과와 상태를 보내므로 결정론이 필요 없다.
- 접속은 IP 직접 입력(TCP와 UDP 모두 포트 7777). 판 도중 클라이언트가 나가면 호스트는 판을 이어 가고 같은 방으로 다시 들어올 수 있다(재접속). 호스트가 나가면 판이 끝나고 시작 화면으로 돌아간다. 호스트 이주는 없다.

```
[호스트]  KitchenState 원본 + KitchenRules ─ 판정 ┐
   ^ HostCommands (자기 요청은 소켓 없이 직접 실행)  │ TCP: 스냅샷, 응답, 알림
   │ TCP: 상호작용 요청, 미니게임 결과                v
[클라이언트] ClientCommands ───────── KitchenState 복사본 (HUD, 프롬프트용)
양방향 TCP 1초: Ping/Pong 하트비트
양방향 UDP 20Hz: 보낸 시각, 위치, 이동 방향, PlayerActivity
```

## 시작 흐름

1. `MainMenu` 씬에서 2 PLAYERS를 누르면 연결 창이 뜬다. HOST로 방을 열거나 IP를 넣고 JOIN한다. X는 연결을 끊고 창을 닫는다.
2. 연결되면 양쪽이 `Main` 씬을 비동기로 불러온다. 불러오는 동안에도 `NetworkSession`이 패킷을 처리해 하트비트가 끊기지 않는다.
3. 클라이언트는 씬이 준비되면 `ClientReady`를 보낸다. 호스트가 먼저 준비되지 않았으면 메시지는 세션이 보관했다가 넘긴다.
4. 호스트는 자기 씬이 준비되고 `ClientReady`를 받으면 스냅샷과 `MatchStart`를 보내 판을 시작한다.
5. 끊기면 `MainMenu`로 돌아가 연결 창에 이유를 보여준다. 단, 판이 시작된 뒤 클라이언트가 나가면 호스트는 남는다(아래 "나가기와 재접속").

SINGLE PLAYER는 연결 없이 바로 `Main`으로 넘어간다. 에디터에서 `Main`을 바로 실행해도 혼자 하기로 시작한다.

## 나가기와 재접속 (2026-11-30)

- 호스트의 `NetPeer`는 상대가 끊겨도(`Bye`, 소켓 닫힘, 5초 시간 초과) 닫히지 않는다. 그 연결만 내려놓고 `RemoteLeft`를 낸 뒤 다음 접속을 받는다. 새 접속은 새 UDP 토큰을 받으므로 나간 쪽이 늦게 보낸 UDP는 버려진다.
- `NetworkSession.MatchInProgress`가 켜진 뒤(판 시작 이후)에만 호스트가 남는다. 씬을 불러오는 중에 나가면 예전처럼 시작 화면으로 돌아간다. 결과창을 보는 중에는 새 접속을 `MATCH ALREADY ENDED`로 거절한다.
- 호스트는 상대의 위치를 `PlayerSlotRecord`에 기억한다. 상대가 나갈 때 마지막으로 받은 UDP 위치다. 미니게임 중에는 이동이 잠겨 있으므로 이 위치가 곧 그 발판 앞이다.
- 손의 물건과 자취는 `KitchenState`에 있어(아래 "손에 든 물건") 상대가 나가도 그대로 남는다.
- 나가면 호스트는 `KitchenRules.AbandonSessions`로 그 플레이어의 세션을 진행도 없이 닫는다(주문 선점, 쌓기의 접시와 쌓기대, 설거지통과 도마 점유가 풀린다). 세션을 열며 가져간 재료(번, 고기, 야채, 닦지 못한 접시)는 그 플레이어의 손에 돌아간다. 상대 캐릭터를 숨기고 `PLAYER 2 LEFT - WAITING TO REJOIN`을 띄운다.
- 다시 들어와 `ClientReady`가 오면, 기억한 위치에서 `SpawnPlacement.FindFree`로 호스트 캐릭터, 벽과 겹치지 않는 가장 가까운 빈자리를 찾는다(`KitchenSettings.rejoin*`). 그다음 스냅샷(손 포함)과 `MatchStart`(남은 시간, 자리, 호스트 자리, 재접속 여부)를 보내고 `PLAYER 2 REJOINED`를 띄운다.

## 손에 든 물건 (2026-12-05)

설계: `Docs/superpowers/specs/2026-12-05-held-item-authority-design.md`

- 두 플레이어의 손(물건, 개수, 자취)은 `KitchenState`에 있고 호스트가 원본을 갖는다. 플레이어 번호는 호스트(혼자 하기 포함) 0, 클라이언트 1이다.
- 손을 바꾸는 길은 `KitchenRules`뿐이다: 공용 자리(`UseSpot`), 창고(`UseStorage`), Esc 내려놓기(`ReturnItem`), 장소 상호작용(`Interact`). 요청에는 손의 물건을 싣지 않고 호스트가 상태에서 읽는다.
- 장소의 손 조건(번 Bun, 패티 Meat, 손질 Veggie, 설거지 DirtyPlate, 서빙 Burger)을 호스트가 다시 본다(`KitchenRules.HandReason`). 미니게임 세션을 열면 재료를 세션에 옮기고 손을 비운다. 설거지 수량은 손의 접시 수(상한 `MaxPlatesPerWash`)이고, 기록의 접시 수가 다르면 `DishVerifier`가 거부한다.
- 세션이 닫힐 때: 끝까지 하면 재료를 쓴다. 나가거나(Esc, 시작 실패, 연결 끊김) 하면 재료를 손에 돌려준다. 결과가 거부되면 번, 패티, 손질 재료는 돌려주지 않고, 설거지는 닦지 못한 접시를 돌려준다.
- 미니게임 세션이 열려 있는 플레이어의 손 변경과 다른 상호작용은 `FINISH THE MINI-GAME FIRST`로 거절한다. 돌려줄 손이 비어 있어야 하기 때문이다.
- 창고에서 꺼낼 수 있는 물건은 호스트가 판을 시작할 때 씬의 `ItemStorage` 칸으로 정한다.
- 화면의 손(`PlayerAvatar`)은 표시용 사본이다. `NetworkGame`이 `KitchenState.Changed` 때 두 캐릭터의 손을 상태에 맞춘다. 클라이언트는 응답 직전에 오는 스냅샷으로 손이 바뀌므로 왕복 지연만큼 늦게 반응한다(창고 포함).
- 클라이언트 연결 창에는 마지막 호스트 주소가 미리 채워지고 `JOIN AGAIN TO REJOIN` 안내가 붙는다.
- 같은 사람인지는 확인하지 않는다. 2인용이라 빈자리에 들어온 같은 버전의 클라이언트가 그 자리를 이어받는다.

## 누가 무엇을 결정하나

| 대상 | 결정하는 쪽 |
|---|---|
| 돈, 접시, 손질 게이지, 주문, 주문 진행, 선점 | 호스트 (`KitchenRules`, `KitchenState`) |
| 주문 타이머, 레시피 랜덤 | 호스트 |
| 미니게임 진행 | 플레이하는 쪽 |
| 미니게임 채점 | 호스트 자신과 혼자 하기는 자기 채점. 비호스트는 호스트가 입력 기록을 다시 계산해 정한다 |
| 패티 성공 구간 시드 | 호스트 (세션을 열 때 정해 `InteractResponse`로 보낸다) |
| 손에 든 물건 | 호스트 (`KitchenState`의 손, 스냅샷으로 보낸다) |
| 내 캐릭터 이동 | 각자. 호스트가 비호스트의 위치를 검증한다(아래 "이동 위치와 상호작용 거리 검증") |

## 파일

| 파일 | 역할 |
|---|---|
| `Network/UdpTransport` | UDP 소켓, 수신 스레드, 수신 큐, 유실과 지연 시뮬레이션 |
| `Network/TcpStream` | TCP 연결 하나. 길이 접두 프레임, 수신 스레드, 수신 큐, 지연 시뮬레이션 |
| `Network/NetPacket` | UDP 헤더(8바이트: 프로토콜 ID, 세션 토큰, 순번), 순번 비교 |
| `Network/NetPeer` | TCP 접속 받기와 핸드셰이크, 거절, 하트비트와 끊김 감지, UDP 짝 맞추기 |
| `Network/NetMessages` | 메시지 직렬화 |
| `Network/NetworkSession` | 메뉴에서 만든 연결을 게임 씬까지 유지하고 씬 전환을 맡는다 (`DontDestroyOnLoad`) |
| `Network/NetworkGame` | 게임 씬에서 연결과 게임을 잇는다. 메시지 처리의 경계이다 |
| `Network/NetworkLobbyUI` | 메인 메뉴의 2인 플레이 연결 창 |
| `Network/ClientCommands`, `Kitchen/IKitchenCommands` | 명령 경로. 호스트는 직접 실행, 클라이언트는 요청 |
| `Core/KitchenRules`, `Core/KitchenSnapshot` | 장소 규칙과 세션 표, 전체 상태 |
| `Kitchen/RemotePlayerView` | 상대 캐릭터 보간과 활동 표시 |

## 패킷과 메시지

TCP 프레임: `[길이 4바이트][종류 1바이트][내용]`. 종류는 Hello, Welcome, Reject, Bye, Ping, Pong, Message. 내용은 최대 64KB이고, 넘는 길이를 받으면 연결을 끊는다.

UDP 헤더: 프로토콜 ID 2, 세션 토큰 4, 순번 2바이트. 토큰은 호스트가 Welcome으로 정해 준다. 호스트는 토큰이 맞는 패킷의 보낸 주소를 상대의 UDP 주소로 삼는다. 공유기 뒤에서 클라이언트 포트가 바뀌어도 따라간다. 그래서 첫 UDP 패킷을 받기 전에는 호스트가 위치를 보내지 않는다.

| 방향 | 메시지 | 채널 |
|---|---|---|
| 양방향 | `PlayerState`(보낸 시각, 위치, 방향, 활동) | UDP |
| C->S | `InteractRequest`(reqId, stationId) | TCP |
| C->S | `ItemRequest`(reqId, 모드: 자리/되돌리기/창고, 자리, 창고 물건) | TCP |
| S->C | `ItemResponse`(reqId, 수락, 이유) | TCP |
| C->S | `MiniGameDone`(sessionId, stars, value, 입력 기록) | TCP |
| C->S | `MiniGameLeave`(sessionId, 부분 결과, 입력 기록. 설거지만, 나머지는 없음) | TCP |
| S->C | `InteractResponse`(reqId, 결과, sessionId, orderId, 수량, 패티 시드, 서빙 결과) | TCP |
| S->C | `StateSnapshot`(전체 주방 상태, 두 플레이어의 손) | TCP |
| C->S | `ClientReady`(게임 씬 준비 완료) | TCP |
| S->C | `Notify`(문구), `MatchStart`(남은 시간, 내 자리, 호스트 자리, 재접속 여부) | TCP |

제어 프레임(TCP): `Hello`(프로토콜 버전, 데이터 해시), `Welcome`(UDP 세션 토큰), `Reject`(이유), `Bye`, `Ping`/`Pong`(1초 하트비트 겸 왕복 시간 측정).

**상태는 이벤트 대신 전체 스냅샷으로 보낸다.** 크기가 작고 변경이 드물어 비용이 낮고, 어긋나도 다음 스냅샷이 바로잡는다. 응답과 알림을 보내기 직전에 스냅샷을 먼저 보내므로, 클라이언트는 응답의 orderId를 항상 찾을 수 있다.

신뢰성 메시지 하나는 `NetPeer.MaxReliablePayload`(64KB) 이내여야 한다. 진행 중 주문 상한(`KitchenSettings.maxActiveOrders`, 기본 4, 최대 64)을 다 채운 스냅샷도 이 안에 드는지 테스트로 확인한다. UDP 위치 패킷은 수십 바이트라 조각날 일이 없다.

## 신뢰성과 끊김

- 순서 보장과 재전송은 TCP에 맡긴다. `NoDelay`로 Nagle을 꺼서 작은 메시지가 모이느라 늦어지지 않게 한다.
- TCP는 상대가 말없이 사라지면(전원, 케이블) 바로 알려 주지 않는다. 그래서 1초마다 Ping을 보낸다. TCP나 UDP 어느 쪽으로든 받으면 수신 시각을 갱신한다.
- 2초간 수신이 없으면 `CONNECTION UNSTABLE` 안내, 5초면 끊김으로 처리한다. 상대 소켓이 닫히면(프로그램 종료 등) 바로 끊김이다.
- 왕복 시간은 Pong으로 재고 지수 평균(새 값 비중 0.125)으로 다듬는다.
- 나갈 때는 `Bye`를 TCP로 한 번 보낸다. 접속 대기 중 취소도 알린다.
- 이전의 직접 만든 신뢰성 UDP 계층(`ReliableChannel`, `NetConnection`)은 2026-11-20에 지웠다. git 기록에 남아 있다.

## 예외 처리 원칙

- 수신 스레드의 예외는 스레드 안에서 모두 막는다. 빠져나가면 프로세스가 죽을 수 있다.
- 메시지 처리 예외는 `NetworkGame.HandleMessage`에서 막고 기록한다. 빠져나가면 뒤에 받은 메시지 전달까지 멈추기 때문이다.
- 수신 스레드(UDP, TCP)의 예외도 같은 원칙이다. TCP 길이가 상한을 넘거나 수신 큐가 넘치면 그 연결만 끊는다.
- 잘린 메시지와 알 수 없는 종류는 버리고 연결은 유지한다. 위치에 NaN이 있으면 적용하지 않는다.
- 상태를 바꾸는 메시지는 TCP로 온 것만 처리한다. 토큰이 맞지 않는 UDP 패킷은 버린다.
- 접속 시 프로토콜 버전과 데이터 해시(메뉴, 복사본이 쓰는 한도, 미니게임 설정)를 비교해 다르면 거절한다. 메시지 형식을 바꾸면 `NetPeer.ProtocolVersion`을 올린다. (2026-12-05: 16)
- 입력 기록이 깨졌거나 길이 상한(`MiniGameLogCodec`)을 넘으면 메시지 전체를 버리지 않고 기록만 없는 것으로 읽는다. 호스트는 그 결과를 거부하고 세션을 닫는다. 메시지를 버리면 세션과 주문 선점이 풀리지 않기 때문이다.

## 미니게임 결과 재현 검증 (2026-12-03)

설계: `Docs/superpowers/specs/2026-12-03-minigame-replay-verification-design.md`

- 비호스트의 미니게임은 Logic에 들어간 입력을 기록(`MiniGameLog`)하고 결과와 함께 보낸다. 시각은 `Time.time`이 아니라 Logic에 넣은 deltaTime의 합이다.
- 호스트는 `KitchenRules.CompleteVerified`/`LeaveVerified`에서 세션 주인 확인 뒤 `MiniGameVerifierSet`으로 기록 형식, 재현, 시간 창을 차례로 본다. 검증기는 `GameManager`가 미니게임 프리팹의 설정으로 만든다.

| 게임 | 기록 | 호스트 재현 |
|---|---|---|
| 번 | 누른 시각 | 새 `BunGaugeLogic`을 그 시각까지 돌리고 누른다 |
| 패티 | 라운드별 누른 시각 | 호스트가 정한 시드와 주문 굽기로 `PattyGrillLogic`을 돌린다 |
| 쌓기 | 쌓은 재료와 시각, 시간 초과 여부 | 주문 레시피와 프리팹 슬롯의 사용 제한으로 `StackAssemblyLogic`에 쌓는다 |
| 설거지 | 0.1초 구간별 (프레임 수, 인정 거리) | 구간마다 거리 <= 프레임 x maxStep, 프레임 <= 최대 FPS를 보고 닦은 접시 수를 센다 |
| 손질 | 칼질 시각 | 칼질 수와 최소 간격을 본다 |

| 판정 | 처리 |
|---|---|
| 재현 결과가 주장과 같다 | 그대로 적용 |
| 기록은 정상, 주장이 다르다 | 호스트 값을 적용하고 `RESULT CORRECTED` |
| 시간 창 위반, 형식 오류, 기록 없음 | 적용하지 않고 선점과 점유를 풀며 `RESULT REJECTED` |

- 시간 창: 기록의 플레이 시간(play)이 세션을 연 뒤 흐른 시간(elapsed)보다 길면 거부한다. `elapsed - play`가 `verifyBaseOverhead + 라운드 수 x verifyOverheadPerRound`(기본 6초 + 2.5초)를 넘어도 거부한다. 결과를 정해 두고 시각을 나중에 골라 적는 것을 막는다.
- 프레임마다 Tick한 값과 한 번에 Tick한 값의 부동소수점 차이는 `verifyTimeTolerance`(기본 0.002초)만큼 봐준다(번, 패티). 설거지 접시 수는 접시 1장의 0.01% 차이를 봐준다.
- 교정과 거부는 그 클라이언트 화면과 호스트 화면(`PLAYER 2 RESULT ...`)에 뜨고, 모든 판정은 호스트 콘솔에 `[Verify]`로 남는다(주장값, 호스트값, play, elapsed, 오버헤드). 시간 창 기본값을 실제 플레이로 보정할 때 이 오버헤드 값을 본다.
- 연결은 끊지 않는다. 협동 게임이고 시연에서 결과가 눈에 보이는 편이 낫다.
- 시연용 변조: 에디터와 개발 빌드의 클라이언트에서 F9(또는 `NetworkGame`의 `tamper`)로 `InflateClaim`(주장만 3별, 설거지는 다 닦았다고 주장 -> 교정), `FakeBunTime`(번 누른 시각을 제한 시간 직전의 정중앙 시각으로 바꿈 -> 거부)을 고른다. 릴리스 빌드에서는 아무것도 하지 않는다.

## 동시 접근 규칙

- 번, 패티, 쌓기: 주문 선점으로 중복을 막는다. 먼저 온 요청이 가장 오래된 주문을 받는다.
- 설거지통, 도마: 한 번에 한 명. 나중 요청은 `SINK IN USE`, `CUTTING BOARD IN USE`로 거절한다.
- 마지막 접시: 먼저 온 요청이 가져가고, 늦은 쪽은 `NO CLEAN PLATE`로 거절한다.

## 이동 위치와 상호작용 거리 검증 (2026-12-05)

호스트는 비호스트의 UDP 위치를 그대로 그리지 않고 `MovementVerifier`(Unity 비의존)로 걸어서 갈 수 있는 위치인지 본다.

- 영역: `KitchenSettings.moveAreaMin/Max`(기본 화면 크기) 밖이면 거부한다.
- 속도: 마지막으로 통과한 위치에서 `playerSpeed x moveSpeedTolerance x 경과 시간`보다 멀면 거부한다. 경과 시간은 상대가 적어 보낸 시각(`SentAt`)으로 재므로 패킷이 몰리거나 유실되어도 맞다. 순간적인 초과(물리 밀림)는 `moveSlack`만큼 모아 둔 여유로 갚고, 여유는 초당 `moveSlack`씩 다시 찬다.
- 시계: 보낸 시각이 거꾸로 가거나, 상대 시계가 호스트 시계보다 `moveClockTolerance` 넘게 앞서면 거부한다. 시각을 부풀려 허용 거리를 늘리는 것을 막는다. 기준은 가장 늦게 온 패킷의 오프셋이고, 지연이 튄 뒤 풀리도록 초당 `moveClockRecovery`씩 내려온다.
- 거부한 패킷은 그리지 않고 기준도 바꾸지 않는다. 정상 플레이어는 다음 패킷에서 흐른 시간만큼 허용 거리가 늘어 스스로 풀린다. 판 시작과 재접속 때 호스트가 놓은 자리로 기준을 새로 잡는다.
- 활동: 걷기와 서 있기만 상대 값을 쓰고, 미니게임 활동은 호스트가 그 플레이어의 미니게임 세션을 열어 둔 동안만 믿는다.
- 상호작용 거리: `InteractRequest`와 `ItemRequest`(놓기/집기, 창고)는 통과한 마지막 위치에서 대상 장소나 자리까지 `interactRange + interactRangeTolerance` 안일 때만 규칙에 넘긴다. 멀면 `TOO FAR AWAY`로 거절한다. 되돌리기(Esc)는 원래 멀리서 하는 동작이라 보지 않는다. 자리는 `IItemSpot.Serves`로 찾는다.
- 위반(위치 거부, 거리 거절)은 `[Verify]` 경고로 남기고, `moveViolationWindow`초 안에 `moveViolationLimit`번 쌓이면 `AbnormalAccess`를 양쪽에 알린다.
- 호스트가 자기 값으로 검증하므로 `playerSpeed`, `interactRange`를 접속 해시에 넣었다. 캐릭터 속도도 이제 `KitchenSettings.playerSpeed`를 쓴다.

## 범위 밖, 알려진 한계

- 호스트 이주, 인터넷 매칭, 홀펀칭, 암호화, 패킷 위조 방지
- 결과 위조: 입력 기록 재현과 시간 창으로 막는다. 다만 클라이언트를 고쳐 그럴듯한 기록을 실시간으로 만들어 보내는 봇은 막지 못한다. 시간 창 여유(기본 8.5초, 번 마커 주기 약 1.2초) 안에서는 누른 시각을 골라 적을 수도 있다.
- 호스트 자신의 결과는 검증하지 않는다. 호스트가 신뢰 기준이다.
- 이동 검증은 벽을 보지 않는다. 걷는 속도 안에서 벽이나 조리대를 통과하는 조작은 막지 못한다(위치는 화면 영역과 속도로만 본다).
- 거부된 위치를 클라이언트에 바로잡아 주지 않는다. 조작한 클라이언트는 자기 화면에서 다른 곳에 있지만, 호스트 화면과 상호작용 판정은 마지막으로 통과한 위치를 쓴다.
- 시계를 1.1배보다 느리게 빨리 돌리는 조작은 시계 검사로 잡지 못한다. 그만큼 더 가는 거리는 속도 여유(1.25배) 안이다.
- 쌓기의 재료 사용 제한은 프리팹의 `StackAssemblyView` 슬롯 값이라 접속 해시에 들어가지 않는다. 양쪽 프리팹이 다르면 정상 결과가 교정되거나 거부될 수 있다.
- `DishWashMiniGame.SetInitialProgress`(이어 닦기)를 쓰면 기록에 이전 진행도가 없어 교정된다. 지금은 쓰는 곳이 없다.
- 인터넷 접속에는 TCP와 UDP 7777 둘 다 포트 포워딩이 필요하다. 처음 실행할 때 Windows 방화벽 허용이 필요하다(TCP, UDP 모두).
- 미니게임 진행도는 공유하지 않는다. 상대 화면에는 활동 상태만 글자로 보인다(애니메이션은 `PlayerAvatar.ActivityChanged`에 연결).
- 설거지통, 도마 점유는 호스트만 알기 때문에, 프롬프트는 사용 가능으로 보이고 눌렀을 때 거절된다.
- 호스트는 지연이 0이고 클라이언트만 왕복 지연만큼 늦게 반응한다.

## 테스트

- 단위 테스트: `Assets/Tests/Editor/KitchenRulesTests.cs`, `MiniGameVerifierTests.cs`(검증기, 규칙 연결, 기록 직렬화), `MovementVerifierTests.cs`(이동 검증, 위반 횟수)
- 실제 TCP/UDP 통합 테스트: 플레이 모드에서 `Tools/Network Test` 메뉴. 결과는 콘솔에 `[E2E]`로 남는다. 변조 결과의 교정과 거부는 `Host Catches Tampered Results`로 본다.
- 플레이 중에 코드를 수정하지 않는다. 재컴파일되면 정적 상태가 사라져 오류가 쏟아진다.
