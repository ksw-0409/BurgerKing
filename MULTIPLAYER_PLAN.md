# 2인 협동 네트워크 구조

> 2026-11-04 구현 기준. 처음 구상(2026-10-25)의 NGO/Relay 추천은 순수 UDP 리슨서버로 대체했다. 작업 내역은 [Docs/WorkLogs/README_KSW.md](Docs/WorkLogs/README_KSW.md) 참고.

## 요약

- 한 플레이어의 컴퓨터가 서버를 겸한다(리슨서버). 전송은 `UdpClient`에 신뢰성 계층을 직접 구현했다.
- **호스트 권한 + 미니게임은 각자 판정.** 미니게임은 내 컴퓨터에서 판정하고 결과만 보내며, 호스트가 주방 상태의 원본을 갖는다.
- 결정론적 락스텝이 아니다. 락스텝은 입력을 교환해 양쪽이 같은 계산을 하는 방식이고, 여기서는 결과와 상태를 보내므로 결정론이 필요 없다.
- 접속은 IP 직접 입력(포트 7777). 끊기면 판이 끝나고 시작 화면으로 돌아간다. 재접속과 호스트 이주는 없다.

```
[호스트]  KitchenState 원본 + KitchenRules ─ 판정 ┐
   ^ HostCommands (자기 요청은 소켓 없이 직접 실행)  │ 신뢰성: 스냅샷, 응답, 알림
   │ 신뢰성: 상호작용 요청, 미니게임 결과            v
[클라이언트] ClientCommands ───────── KitchenState 복사본 (HUD, 프롬프트용)
양방향 비신뢰성 20Hz: 보낸 시각, 위치, 이동 방향, PlayerActivity
```

## 시작 흐름

1. `MainMenu` 씬에서 2 PLAYERS를 누르면 연결 창이 뜬다. HOST로 방을 열거나 IP를 넣고 JOIN한다. X는 연결을 끊고 창을 닫는다.
2. 연결되면 양쪽이 `Main` 씬을 비동기로 불러온다. 불러오는 동안에도 `NetworkSession`이 패킷을 처리해 하트비트가 끊기지 않는다.
3. 클라이언트는 씬이 준비되면 `ClientReady`를 보낸다. 호스트가 먼저 준비되지 않았으면 메시지는 세션이 보관했다가 넘긴다.
4. 호스트는 자기 씬이 준비되고 `ClientReady`를 받으면 스냅샷과 `MatchStart`를 보내 판을 시작한다.
5. 언제든 끊기면 `MainMenu`로 돌아가 연결 창에 이유를 보여준다.

SINGLE PLAYER는 연결 없이 바로 `Main`으로 넘어간다. 에디터에서 `Main`을 바로 실행해도 혼자 하기로 시작한다.

## 누가 무엇을 결정하나

| 대상 | 결정하는 쪽 |
|---|---|
| 돈, 접시, 손질 게이지, 주문, 주문 진행, 선점 | 호스트 (`KitchenRules`, `KitchenState`) |
| 주문 타이머, 레시피 랜덤 | 호스트 |
| 미니게임 진행과 채점 | 플레이하는 쪽. 호스트는 세션 주인 확인과 값 범위 보정만 한다 |
| 내 캐릭터 이동 | 각자. 호스트는 검증하지 않는다 |

## 파일

| 파일 | 역할 |
|---|---|
| `Network/UdpTransport` | 소켓, 수신 스레드, 수신 큐, 유실과 지연 시뮬레이션 |
| `Network/NetPacket` | 패킷 헤더(11바이트), 순번 비교 |
| `Network/ReliableChannel` | 순서 보장 재전송, 선택 확인, 왕복 시간 측정 |
| `Network/NetConnection` | 상대 한 명과의 연결. 소켓을 몰라 가짜 전송으로 테스트할 수 있다 |
| `Network/NetPeer` | 핸드셰이크, 거절, 끊김 감지 |
| `Network/NetMessages` | 메시지 직렬화 |
| `Network/NetworkSession` | 메뉴에서 만든 연결을 게임 씬까지 유지하고 씬 전환을 맡는다 (`DontDestroyOnLoad`) |
| `Network/NetworkGame` | 게임 씬에서 연결과 게임을 잇는다. 메시지 처리의 경계이다 |
| `Network/NetworkLobbyUI` | 메인 메뉴의 2인 플레이 연결 창 |
| `Network/ClientCommands`, `Kitchen/IKitchenCommands` | 명령 경로. 호스트는 직접 실행, 클라이언트는 요청 |
| `Core/KitchenRules`, `Core/KitchenSnapshot` | 장소 규칙과 세션 표, 전체 상태 |
| `Kitchen/RemotePlayerView` | 상대 캐릭터 보간과 활동 표시 |

## 패킷과 메시지

패킷 헤더: 프로토콜 ID, 종류, 순번, 누적 확인, 선택 확인 32비트. 모든 패킷이 확인을 함께 싣는다.

| 방향 | 메시지 | 채널 |
|---|---|---|
| 양방향 | `PlayerState`(보낸 시각, 위치, 방향, 활동) | 비신뢰성 |
| C->S | `InteractRequest`(reqId, stationId) | 신뢰성 |
| C->S | `MiniGameDone`(sessionId, stars, value) | 신뢰성 |
| C->S | `MiniGameLeave`(sessionId, 부분 결과) | 신뢰성 |
| S->C | `InteractResponse`(reqId, 결과, sessionId, orderId, 수량, 서빙 결과) | 신뢰성 |
| S->C | `StateSnapshot`(전체 주방 상태) | 신뢰성 |
| C->S | `ClientReady`(게임 씬 준비 완료) | 신뢰성 |
| S->C | `Notify`(문구), `MatchStart` | 신뢰성 |

제어 패킷: `Hello`(프로토콜 버전, 데이터 해시), `Welcome`, `Reject`, `Bye`, `Ack`(확인 겸 1초 하트비트).

**상태는 이벤트 대신 전체 스냅샷으로 보낸다.** 크기가 작고 변경이 드물어 비용이 낮고, 어긋나도 다음 스냅샷이 바로잡는다. 응답과 알림을 보내기 직전에 스냅샷을 먼저 보내므로, 클라이언트는 응답의 orderId를 항상 찾을 수 있다.

조각내기가 없어 메시지 하나는 1200바이트 이내여야 한다. 이를 위해 진행 중 주문에 상한을 두었고(`KitchenSettings.maxActiveOrders`, 기본 4, 최대 64), 최대 크기를 테스트로 확인한다.

## 신뢰성과 끊김

- 재전송 대기 시간은 왕복 시간 측정값(RFC 6298 방식)을 따른다. 시작값 200ms, 범위 100ms~1초. 연속 유실 시 두 배씩 늘린다.
- 재전송한 메시지는 왕복 시간 측정에 쓰지 않는다(Karn).
- 2초간 수신이 없으면 `CONNECTION UNSTABLE` 안내, 5초면 끊김으로 처리한다.
- 나갈 때는 `Bye`를 3번 보낸다. 접속 대기 중 취소도 알린다.

## 예외 처리 원칙

- 수신 스레드의 예외는 스레드 안에서 모두 막는다. 빠져나가면 프로세스가 죽을 수 있다.
- 메시지 처리 예외는 `NetworkGame.HandleMessage`에서 막고 기록한다. 빠져나가면 뒤에 받은 메시지 전달까지 멈추기 때문이다.
- 잘린 메시지와 알 수 없는 종류는 버리고 연결은 유지한다. 위치에 NaN이 있으면 적용하지 않는다.
- 상태를 바꾸는 메시지는 신뢰성 채널로 온 것만 처리한다.
- 접속 시 프로토콜 버전과 데이터 해시(메뉴, 복사본이 쓰는 한도)를 비교해 다르면 거절한다. 메시지 형식을 바꾸면 `NetPeer.ProtocolVersion`을 올린다.

## 동시 접근 규칙

- 번, 패티, 쌓기: 주문 선점으로 중복을 막는다. 먼저 온 요청이 가장 오래된 주문을 받는다.
- 설거지통, 도마: 한 번에 한 명. 나중 요청은 `SINK IN USE`, `CUTTING BOARD IN USE`로 거절한다.
- 마지막 접시: 먼저 온 요청이 가져가고, 늦은 쪽은 `NO CLEAN PLATE`로 거절한다.

## 범위 밖, 알려진 한계

- 호스트 이주, 재접속, 인터넷 매칭, 홀펀칭, 암호화, 패킷 위조 방지
- 결과 위조와 상호작용 거리 검증: 협동이고 판정을 클라이언트에 맡기기로 했으므로 세션 주인 확인과 값 범위 보정까지만 한다.
- 인터넷 접속에는 포트 포워딩이 필요하다. 처음 실행할 때 Windows 방화벽 허용이 필요하다.
- 미니게임 진행도는 공유하지 않는다. 상대 화면에는 활동 상태만 글자로 보인다(애니메이션은 `PlayerAvatar.ActivityChanged`에 연결).
- 설거지통, 도마 점유는 호스트만 알기 때문에, 프롬프트는 사용 가능으로 보이고 눌렀을 때 거절된다.
- 호스트는 지연이 0이고 클라이언트만 왕복 지연만큼 늦게 반응한다.

## 테스트

- 단위 테스트: `Assets/Tests/Editor/ReliableChannelTests.cs`, `KitchenRulesTests.cs`
- 실제 UDP 통합 테스트: 플레이 모드에서 `Tools/Network Test` 메뉴. 결과는 콘솔에 `[E2E]`로 남는다.
- 플레이 중에 코드를 수정하지 않는다. 재컴파일되면 정적 상태가 사라져 오류가 쏟아진다.
