# Hambugi on & on

햄버거집 협동 게임. 칸막이로 나뉜 햄버거 가게 주방에서 두 플레이어가 재료와 접시를 주고받으며 3분 안에 주문을 처리하는 2D 탑다운 협동 게임입니다.

- 기간: 2026년 9월 ~ 2026년 12월 (2026년 2학기)
- 팀: (i)
- 시연 영상: https://youtu.be/u4qh-q0lvEs

| 역할 | 이름 |
| --- | --- |
| 기획 | 노승준 |
| 프로그래밍 | 강승우, 신호철 |
| 아트 | 김준오, 이영우 |

## 게임 소개

번 자르기, 패티 굽기, 쌓기, 설거지, 채소 다지기 다섯 공정이 각각 미니게임이고, 미니게임 판정(별 0~3개)이 버거값에 반영됩니다.
깨끗한 접시와 다진 채소가 병목 자원이어서 조리만 해서는 주방이 멈추고, 두 사람이 역할을 잘 나눠야 합니다.
혼자 하기도 지원합니다.

### 진행 순서

1. **주문** - 일정 간격으로 자동으로 쌓입니다(최대 4개).
2. **번 자르기** - 게이지 타이밍 미니게임
3. **패티 굽기** - 그릴 미니게임
4. **채소 다지기** - 쌓기에 쓸 채소 손질
5. **재료 쌓기** - 레시피대로 재료를 쌓기 (깨끗한 접시 1장, 다진 채소 1인분 사용)
6. **서빙** - 완성된 버거를 제공하고 보상 획득
7. **설거지** - 더러워진 접시를 닦아 다시 사용

주문 생성을 뺀 모든 단계는 플레이어가 물건을 들고 옮기며, 벽 건너편으로는 중앙 전달대를 거칩니다. 운반 중 Esc로 되돌릴 수 있습니다.
한 판은 180초이고, 영업이 끝나면 결과창에서 서빙한 버거와 가게 등급을 보여 줍니다.

### 등급 / 가격

- 번 + 패티 + 쌓기 별 합계(0~9)로 버거 등급(S/A/B/C/D) 결정
- 가격 = 기본 가격 + 별당 가격 x 별 합계
- 기준값은 `KitchenSettings`에서 조정

## 네트워크

Netcode, Mirror, Photon 같은 네트워크 라이브러리 없이 `System.Net.Sockets`로 직접 구현했습니다.

- 한 플레이어가 서버를 겸하는 리슨서버, 호스트 권한 구조
- 신뢰성 메시지는 TCP, 위치 동기화는 UDP
- 패킷 헤더, 신뢰성 채널, 접속 절차, 하트비트 직접 구현
- 클라이언트가 나가도 게임이 유지되고 다시 접속 가능
- 호스트가 클라이언트 요청을 검증 (세션 주인 확인, 값 범위 보정, 미니게임 입력 기록 재현, 이동 검증)

자세한 구조는 [`MULTIPLAYER_PLAN.md`](MULTIPLAYER_PLAN.md)에 정리되어 있습니다.

## 개발 환경

- Unity **6000.3.24f1**, URP 2D
- C# (.NET 표준 라이브러리)
- Input System

## 시작하기

1. [Unity Hub](https://unity.com/download)에서 위 버전의 에디터를 설치합니다.
2. 저장소를 클론합니다.
   ```bash
   git clone https://github.com/ksw-0409/Hambugi-on-and-on.git
   ```
3. Unity Hub에서 **Add -> Add project from disk**로 폴더를 추가해 엽니다.
4. `Assets/Scenes/MainMenu.unity`를 열고 Play 합니다.
5. 2인 플레이는 한 쪽이 호스트를 열고, 다른 쪽이 호스트 주소로 접속합니다.

## 프로젝트 구조

```
Assets/
├─ Art/            아트 리소스 (주방 타일, 캐릭터, UI)
├─ Data/           ScriptableObject 설정, 레시피 데이터
├─ Prefab/         프리팹 (Kitchen, MiniGames)
├─ Scenes/
│  ├─ MainMenu          시작 화면
│  ├─ Main              주방 본편
│  ├─ ResultScene       결과 화면
│  └─ MiniGame_*        미니게임 단독 테스트용 (Bun, Patty, Stack, Dish)
├─ Scripts/
│  ├─ Core/       게임 총괄 (GameManager, KitchenState, KitchenRules, 스냅샷, 결과)
│  ├─ Kitchen/    주방 로직 (플레이어, 장소, 주문, 전달대, HUD, 가격/등급)
│  ├─ MiniGames/  미니게임 (Bun, Patty, Stack, Dish, Prep, 공통 모듈, 검증)
│  ├─ Menu/       메인 화면, 캐릭터 선택, 환경설정
│  └─ Network/    UDP/TCP 전송, 접속, 메시지, 연결 창, 씬 전환
└─ Tests/Editor/  단위 테스트, Tools/Network Test 메뉴의 TCP/UDP 테스트
Docs/             중간/최종 보고서, 작업 기록
```

## 코드 구성

코드는 화면/입력, 명령/미니게임, 규칙/검증, 네트워크 4계층으로 나뉩니다.

- **화면 / 입력** (`Menu`, `Kitchen`) - `PlayerInteractor`, `Station`, `MiniGameStation`, HUD. 키 입력을 받아 가까운 장소에 넘기고 화면을 그리며, 주방 상태를 직접 바꾸지 않습니다.
- **명령 / 미니게임** (`Kitchen`, `MiniGames`) - `GameManager`, `IKitchenCommands`, `MiniGameHost`, `IMiniGame`. 장소는 `GameManager.Commands`로 요청하고, 각 미니게임은 `Logic` / `View` / `MiniGame` 세 클래스로 나뉩니다.
- **규칙 / 검증** (`Core`, `Verification`) - `KitchenRules`, `KitchenState`, `KitchenSnapshot`, `MiniGameVerifierSet`. 주문, 접시, 선점, 판정, 스냅샷, 결과 재현 검증. Unity에 의존하지 않습니다.
- **네트워크** (`Network`) - `NetworkSession`, `NetworkGame`, `NetPeer`, `UdpTransport`, `TcpStream`. 소켓, 프레임, 접속, 하트비트, 메시지.

## 라이선스

TBD
