# 작업 기록 (2026-10-25)

오늘 작업한 내용: 패티 굽기, 소스 2종, 윗빵으로 끝나는 쌓기, 재료 손질(다지기) 병목.

---

## 1. 레시피 굽기 + 굽기별 패티 미니게임

레시피(StackRecipe SO)에 **패티 굽기**를 추가하고, 패티 미니게임이 주문 레시피의 굽기만큼 굽도록 변경.

| 굽기 | 굽는 횟수 | 뒤집기 |
|---|---|---|
| 레어 | 1번 | 없음 |
| 미디엄 | 2번 | 1번 굽고 나서 |
| 웰던 | 3번 | 2번 굽고 나서 |

- 뒤집기는 항상 **마지막 라운드 직전**에 한다 (자동 계산, `PattyGrillSettings.flipAfterRound` 삭제).
- 별은 굽는 횟수와 상관없이 **3점 만점으로 환산**: `round(성공 수 / 라운드 수 × 3)`

| 굽기 | 0번 성공 | 1번 | 2번 | 3번 |
|---|---|---|---|---|
| 레어 | 0 | 3 | – | – |
| 미디엄 | 0 | 2 | 3 | – |
| 웰던 | 0 | 1 | 2 | 3 |

- 쓰지 않는 라운드 점은 숨긴다.
- 주문서 제목에 `클래식 버거 (미디엄)  #3`, 번/패티 미니게임 위 라벨에도 굽기가 표시된다.
- 굽기 정보가 없는 테스트 씬은 기존처럼 `PattyGrillSettings.rounds`(3번)로 동작.

**관련 파일**
- 새 파일: `Assets/Scripts/Kitchen/Data/PattyDoneness.cs` (굽기 enum + 이름 헬퍼)
- `StackRecipe.cs`(`doneness` 필드), `RecipeInfo.cs`
- `PattyMiniGame.cs`(`SetDoneness`), `PattyGrillLogic.cs`(별 환산), `PattyGrillView.cs`, `PattyGrillSettings.cs`
- `MiniGameStation.cs`(패티 시작 시 굽기 전달), `SideOrderPanel.cs`, `OrderTicketView.cs`

---

## 2. 소스 2종 (케첩 / 머스타드)

- 기존 `Sauce`를 **`Ketchup`**으로 이름만 변경 (값 5 그대로라 기존 에셋 영향 없음).
- **`Mustard`(6)** 추가. 치즈와 구분되게 짙은 겨자색.
- 레시피 인스펙터에서 케첩/머스타드 버튼 중 하나를 눌러 쌓는 순서에 넣는다.
- 쌓기 미니게임에 두 소스 버튼 모두 있음.

---

## 3. 쌓기: 윗빵을 덮으면 끝

- 예전: 레시피 개수만큼 쌓으면 자동으로 윗빵이 덮이며 끝.
- 지금: **윗빵(`TopBun`, 7)이 재료 버튼 중 하나**. 윗빵을 접시에 놓는 순간 덮는 연출 후 채점.
- 개수를 채워도 끝나지 않고, 레시피보다 많이 쌓을 수도 있다 (편집거리로 감점).
- 시간 초과 시에는 예전처럼 자동으로 덮고 끝.
- 윗빵은 **레시피에 넣지 않는다** (인스펙터에 버튼이 안 나옴). 주문서 맨 위에 "윗빵"이 자동 표시된다.

| 상황 | 별 |
|---|---|
| 레시피대로 쌓고 덮기 | 3 |
| 하나 덜 / 하나 더 쌓고 덮기 | 2 |
| 아무것도 안 쌓고 덮기 | 0 |

- 쌓기 프리팹 재료 버튼 8개: 피클 · 패티 · 양상추 · 양파 · 치즈 · 케첩 · 머스타드 · 윗빵 (크기 150→140, 한 줄 재배치).
- 새 버튼(머스타드/윗빵)은 케첩 버튼을 복제해 만들었고 스프라이트는 기본 이미지 → 도트 아트가 생기면 `StackAssemblyView` 슬롯에 스프라이트만 교체.

**관련 파일**
- `IngredientType.cs`, `IngredientVisuals.cs`(`IsRecipeIngredient`), `StackRecipeEditor.cs`
- `StackAssemblyLogic.cs`(`Covered`, 개수 자동 종료 제거), `StackMiniGame.cs`, `StackAssemblyView.cs`(`ConsumeDrop`)
- `Assets/Prefab/MiniGames/StackMiniGame.prefab`

---

## 레시피 현황

| 레시피 | 굽기 | 소스 | 재료 (아래→위) |
|---|---|---|---|
| 클래식 버거 | 미디엄 | 케첩 | 피클, 패티, 양상추, 양파, 치즈, 케첩 |
| 양파 뺀 버거 | 웰던 | 케첩 | 피클, 패티, 양상추, 치즈, 케첩 |
| 심플 버거 | 레어 | 머스타드 | 패티, 양상추, 치즈, 머스타드 |

---

## 4. 재료 손질(다지기) 병목

접시(설거지)에 이은 두 번째 병목 자원. **다진 채소 게이지(인분)**가 있어야 쌓기를 할 수 있다.

### 게이지 규칙
- 최대 **4인분**, 시작 **2인분** (`KitchenSettings` → "손질 재료 (병목)").
- **쌓기 시작 시 버거 1개당 1인분** 소모 (깨끗한 접시 1장과 함께 확보). 쌓기가 취소되면 반환.
- 레시피의 채소 개수와 상관없이 항상 1인분.
- 게이지 0 → STACK에 `NO PREPPED VEGGIES - CHOP FIRST`
- 게이지 가득 → CHOP에 `VEGGIES ARE FULL`
- HUD 접시 줄에 `VEGGIES 2/4` 표시.

### 다지기 미니게임 (CHOP 장소)
- 별 없음. 들어가면 **비어 있는 인분만큼** 다진다.
- **Space 연타**: 1인분 = 8번 (`PrepChopSettings.pressesPerServing`).
- 도마 위 양상추·피클·양파를 칼이 번갈아 내려찍는다. 찍힌 채소가 눌리고 부스러기가 튀고 도마가 흔들린다.
- 진행될수록 채소가 1조각 → 14조각으로 잘게 쪼개지며 퍼진다.
- 진행 바 + `2 / 4` 인분 표시 + 깜빡이는 "SPACE!" 안내.
- **Esc로 나갈 수 있고**, 다 다진 인분만 게이지에 들어간다 (예: 4인분 중 절반 → 2인분).

### 씬 / 프리팹
- Main 씬 `Station_Prep` (라벨 CHOP, 위치 -6, -3.5, SINK 왼쪽).
- `KitchenGame.prepPrefab` ← `Assets/Prefab/MiniGames/PrepChopMiniGame.prefab`
- 설정: `Assets/Data/MiniGames/PrepChopSettings.asset`
- 채소는 Unity 기본 원형 스프라이트 → 통짜 채소 Image의 스프라이트만 바꾸면 조각도 같이 바뀐다.

**관련 파일**
- 새 파일: `Assets/Scripts/MiniGames/Prep/PrepChopLogic.cs`, `PrepChopMiniGame.cs`, `PrepChopView.cs`, `Assets/Scripts/MiniGames/Data/PrepChopSettings.cs`
- `KitchenState.cs`(`PrepServings`, `AddPrep`, `ClaimResult.NoPrep`), `Order.cs`(`PrepReserved`), `KitchenSettings.cs`, `KitchenGame.cs`
- `MiniGameStation.cs`(`Kind.Prep`, `RunPrep`), `KitchenHud.cs`, `MiniGameType.cs`(`Prep`, `Chopping`)

---

## 확인한 것 / 남은 것

- ✅ 컴파일 에러 없음
- ✅ 별 환산, 쌓기 채점, 손질 게이지 차감/반환/최대치, 다지기 진행 계산을 에디터에서 테스트
- ⬜ Play 모드 직접 플레이 확인 필요
  - 굽기별 패티 라운드/뒤집기
  - 쌓기에서 케첩·머스타드 드래그, 윗빵 덮기
  - 다지기 칼/부스러기 연출, 연타 난이도(1인분당 횟수)
- ⬜ CHOP 장소 색이 STACK과 비슷한 초록 → 필요하면 `Station_Prep/Body` 색 변경


## 2026-11-04 Main 씬 주방 타일 배치 (1920x1080)

`Assets/Art/BackGround/example.png` 배치를 Main 씬 Tilemap으로 구성했다.

### 변경 내용
- 타일 임포트 설정(`floor`, `tile_*`): Point 필터, PPU 32, 좌측 하단 피벗, 압축 없음. `example.png`는 그대로 둔다.
- 새 파일 `Assets/Scripts/Kitchen/Editor/KitchenTilemapBuilder.cs`, 메뉴 `Tools/Kitchen/Build Tilemap`. 다시 실행하면 Grid를 지우고 새로 만든다.
- 새 폴더 `Assets/Art/BackGround/Tiles/`: 타일 에셋 21개
- `Assets/Scenes/Main.unity`
  - `World` 아래 `Grid` 추가, 임시 `Floor`, `Wall_*` 제거
  - 카메라 size 5.625, MSAA 끔
  - 스테이션 7개를 대응 타일 위치로 이동, `Body`/`Label` 비활성화(Order만 `Label` 유지)
  - Player 시작 위치 (0,0) -> (-4,0). 원래 위치는 가운데 기둥 안이다.

### 화면 맞춤
- 3배 고정, 한 칸 96px. 예시 19칸 x 9.5칸에 바닥 2줄을 추가하고 좌우에 벽을 반 칸씩 보이게 했다.
- 맨 위 벽 윗면이 화면 기준 24px 잘린다.

### 계획과 달라진 점
- 조리대를 Tilemap 하나(Individual 정렬)로 만들면 정렬 방향과 상관없이 벽 타일이 다른 타일 아래에 그려졌다. 원인은 확인하지 못했다.
- 줄마다 Tilemap을 두고(`Tilemap_Counters_00`~`10`) sorting order로 순서를 고정했다. 충돌은 렌더러 없는 `Tilemap_Collision`에 모았다.
- 타일을 직접 고칠 때는 `Tilemap_Counters_*`와 `Tilemap_Collision`을 함께 수정해야 한다.

### 확인한 것
- 컴파일 및 콘솔 오류, 경고 없음
- 1920x1080 카메라 캡처: 화면이 꽉 차고 타일 순서, 앞면 겹침이 예시와 일치
- 플레이 모드(Rigidbody 속도와 위치 지정): 기둥 아래 통로 통과, 기둥, 위아래 벽, 왼쪽 타일에서 막힘
- 스테이션 7곳 모두 앞에 서면 대상으로 잡힘

### 확인하지 못한 것, 알려진 문제
- 실제 키보드 입력(WASD, Space)과 미니게임 진입은 테스트하지 않았다.
- 카메라 캡처에는 Canvas UI가 나오지 않아, HUD와 타일이 겹치는지 보지 못했다.
- 첫 테스트에서 Bun 앞(2, 3.9)의 대상이 Dish로 한 번 기록되었다. 재시험 4회는 모두 Bun으로 정상이었고, 원인은 확인하지 못했다.
- Order 스테이션은 대응 타일이 없어 왼쪽 위 벽에 임시로 두었다. 위치 결정이 필요하다.
- 재료, 소스, 쓰레기통, 패싱, 접시 타일은 그림과 충돌만 있고 기능은 연결하지 않았다.
- 플레이어가 항상 타일 위에 그려져 아랫벽 돌출부에 발이 가려지지 않는다.
- 1920x1080 외 해상도에서는 3배 정수 배율이 유지되지 않는다.

## 2026-11-04 오른쪽 접시 타일을 벽으로 교체

- `Tilemap_Counters_06`의 칸 (18, 4)를 `tile_plates_return`에서 `tile_wall_basic`으로 교체했다.
- `KitchenTilemapBuilder.cs`의 배치도 같이 바꿔 다시 빌드해도 유지되게 했고, 쓰지 않게 된 매핑 `r`을 지웠다.
- 작업 전부터 씬에 저장 안 된 변경이 있어 씬을 저장하지 않았다. 사용자의 저장이 필요하다.
- `Tiles/tile_plates_return.asset`은 지우지 않고 남겨 두었다.

## 2026-11-04 AGENTS.md를 이 게임에 맞게 수정

- 다른 게임(Stack Deck) 내용이던 제목, 프로젝트 개요를 햄버거집 협동 게임으로 교체했다.
- 프로젝트 구조 섹션과 `UnitySkill/skills/` 로컬 사본 경로를 추가했다.
- 코드 컨벤션의 `Managers.*`를 실제 구조인 `GameManager.Instance`로 바꾸고 `KitchenState` 규칙을 추가했다.
- 공통 작업 절차와 설계 원칙은 그대로 두었다.
- 기획서 PDF는 읽지 못해(PDF 도구 없음) 코드, `README_KSW.md`, `MULTIPLAYER_PLAN.md`를 근거로 썼다. 게임명은 미정으로 적었다.


## 2026-11-04 2인 협동 구현과 네트워크 점검

### 구현
- 순수 UDP 리슨서버, 호스트 권한 구조. 미니게임은 각자 판정하고 결과만 보낸다. 구조는 `MULTIPLAYER_PLAN.md`에 정리했다.
- 요청의 "결정론적 락스텝"은 이 구조에 맞지 않는 용어라 "클라이언트 판정 + 호스트 권한 상태"로 정리했다. 결정론은 필요 없다.
- 새 코드: `Assets/Scripts/Network/`, `Core/KitchenRules.cs`, `Core/KitchenSnapshot.cs`, `Kitchen/IKitchenCommands.cs`, `Kitchen/RemotePlayerView.cs`, `Assets/Tests/Editor/`
- 장소는 상태를 직접 바꾸지 않고 `GameManager.Commands`로 요청한다. 혼자 하기도 같은 경로(`HostCommands`)를 쓴다.
- 상대 활동은 애니메이션이 없어 임시로 머리 위 글자로 표시한다. 애니메이션은 `PlayerAvatar.ActivityChanged`에 연결하면 된다.

### 구현 후 점검에서 고친 결함
- 수신 스레드: 예상 밖 예외가 빠져나가면 프로세스가 죽을 수 있어 모두 막았고, 오류가 계속되면 CPU를 태우지 않게 쉰다. Windows의 포트 닫힘 예외(`SIO_UDP_CONNRESET`)를 끄고 수신 큐에 상한을 두었다.
- 메시지 처리 예외가 위로 빠져나가면 이미 확인한 뒤 메시지의 전달이 멈추던 문제. `NetworkGame.HandleMessage`에서 막고 기록한다.
- 늦게 온 옛 확인을 순번이 절반 넘게 벌어졌을 때 새 확인으로 오해할 수 있던 문제.
- 주소 입력: `IPAddress.TryParse`가 "1"과 IPv6를 받아 응답 없음으로만 끝나던 문제.
- 접속 대기 중 취소를 호스트가 몰라 혼자 판이 시작된 채 5초를 기다리던 문제. 이제 0.3초 안에 돌아간다.
- 플레이 중 재컴파일 때 소켓과 스레드가 남던 문제. `beforeAssemblyReload`에서 닫는다.
- 위치의 NaN 무시, 버전 검사를 방 가득 참보다 먼저 수행, 상태를 바꾸는 메시지는 신뢰성 채널로 온 것만 처리.
- 진행 중 주문 수에 제한이 없어 오래 쌓이면 스냅샷이 1200바이트를 넘어 동기화가 멈출 수 있었다. `KitchenSettings.maxActiveOrders`(기본 32, 최대 64)를 추가했고 혼자 하기에도 적용된다. `maxPendingTickets`도 최대 64로 제한했다.

### 구조 개선
- 재전송: 고정 200ms에서 왕복 시간 측정 기반(100ms~1초)과 연속 유실 시 백오프로 변경.
- 상대 캐릭터 보간: 도착 시각 대신 보낸 시각을 써서 지터가 움직임에 덜 보이게 했다. 메시지 형식이 바뀌어 `ProtocolVersion`을 2로 올렸다.
- 응답과 알림 전에 스냅샷을 먼저 보내 순서를 통일했다.
- 2초 동안 수신이 없으면 `CONNECTION UNSTABLE` 안내.
- 접속 해시에 메뉴 외에 복사본이 쓰는 한도를 포함했다.

### 프로젝트 설정, 씬
- `PlayerSettings.runInBackground`를 켰다. 꺼져 있으면 창이 포커스를 잃을 때 하트비트가 멈춰 끊긴다.
- `EditorBuildSettings`를 Main 씬 하나로 바꿨다. 기존 항목은 없는 SampleScene이었다.
- `Main.unity`에 `NetworkGame`과 `NetworkLobby`를 추가해 저장했다. 이전에 저장되지 않았던 타일 변경도 이 저장에 함께 포함되었다.

### 확인한 것
- 단위 테스트 27개 통과(Test Runner가 아니라 직접 호출): 유실 60%까지, 중복, 순서 뒤바뀜, 순번 순환, 왕복 시간, 백오프, 옛 확인, 규칙, 스냅샷, 최대 스냅샷 크기
- 실제 UDP, 에디터 + 가짜 상대(`Tools/Network Test`). 호스트, 클라이언트 흐름은 유실 20% + 지연 100ms에서 진행했고 양쪽 상태가 일치했다.
  - 3번째 접속과 다른 버전 거절, 설거지통 점유, 활동 표시, 몸 충돌(예상 3.20, 실제 3.21)
  - 잘린 메시지, 없는 종류, 없는 세션과 장소, NaN을 보낸 뒤에도 연결과 정상 요청 유지
  - 미니게임 중 호스트가 말없이 사라지면 2초에 안내, 5.0초에 시작 화면 복귀. 이어서 혼자 하기 정상 시작
- Windows 빌드 성공(오류 0, 경고 0). 빌드를 만들어 컴파일만 확인했고 실행하지는 않았다.

### 확인하지 못한 것, 알려진 문제
- 실제 게임 인스턴스 두 개로 하는 2인 플레이, 실제 키 입력(WASD, Space)
- 패티, 쌓기, 설거지, 손질의 실제 미니게임을 네트워크로 진행하는 것. 명령 경로로만 확인했다. 실제 미니게임은 번만 확인했다.
- 두 컴퓨터 사이의 LAN, 인터넷, Windows 방화벽
- 시작 화면과 HUD의 실제 화면 배치
- 작업 중 플레이 모드 진입 시 유니티 크래시가 한 번 있었다. 스택에 게임 코드가 없어 원인은 확인하지 못했다. 직전에 플레이 중 코드를 수정해 재컴파일이 일어났으므로 관련이 있을 수 있으나 추정이다. 이후 재발하지 않았다.
- 설거지통, 도마 점유는 호스트만 알아서, 프롬프트는 사용 가능으로 보이고 눌렀을 때 거절된다.
- 통로가 한 칸이라 몸 충돌로 서로 막힐 수 있다.
- Order 스테이션 위치는 아직 임시다.

## 2026-11-04 메인 메뉴와 2인 플레이 연결 창

### 구현
- 새 씬 `Assets/Scenes/MainMenu.unity`: 제목, 2 PLAYERS, SINGLE PLAYER, SETTINGS. 빌드 첫 씬으로 지정했다.
- 연결 창: 2 PLAYERS를 누르면 게임 씬으로 가기 전에 뜬다. HOST, IP + JOIN, CANCEL, X(연결을 끊고 닫기).
- 환경설정 창: 음량(저장됨), 전체 화면, X.
- `Network/NetworkSession`(새 파일): 메뉴에서 만든 연결을 씬이 바뀌어도 유지하고 씬 전환을 맡는다. 소켓 생성과 주소 검사를 `NetworkGame`에서 옮겼다.
- 연결되면 양쪽이 `Main`을 비동기로 불러온다. 클라이언트가 준비되면 `ClientReady`를 보내고, 호스트는 그때 판을 시작한다. 메시지 형식이 바뀌어 `ProtocolVersion`을 3으로 올렸다.
- 끊기면 씬을 다시 불러오는 대신 메인 메뉴로 돌아가 연결 창에 이유를 보여준다.
- `Main` 씬의 임시 시작 화면(`NetworkLobby`)을 지웠다. 에디터에서 `Main`을 바로 실행하면 혼자 하기로 시작한다.
- 메뉴에 `GameManager`가 없어 접속 해시 계산을 `KitchenSettings.ComputeContentHash`로 옮겼다.
- 유실 테스트 값은 `NetworkGame`에서 `MainMenu` 씬의 `NetworkLobby` 인스펙터로 옮겼다.
- `NetworkE2E` 테스트는 모두 메인 메뉴에서 시작하도록 바꿨다.

### 확인한 것
- 메인 화면, 연결 창, 환경설정 창을 플레이 모드 화면 캡처로 확인
- 메뉴를 거치는 호스트, 클라이언트 흐름(유실 20%, 지연 100ms) 상태 일치
- 잘못된 메시지, 호스트가 씬을 불러오는 중 상대 이탈(0.30초에 복귀), 미니게임 중 끊김(5.0초에 복귀), 시간 초과, 몸 충돌, 끊긴 뒤 혼자 하기
- X와 CANCEL로 연결이 끊기고 포트가 풀려 다시 HOST 가능, 음량 저장
- 위 테스트의 버튼 조작은 `onClick` 호출이다. 마우스 클릭으로 누른 것이 아니다.
- Windows 빌드 성공(오류 0, 경고 0). 빌드를 6초간 실행해 꺼지지 않고 로그에 오류가 없는 것까지 확인했다. 화면 조작은 하지 않았다.

### 확인하지 못한 것, 알려진 문제
- 빌드 두 개로 하는 실제 2인 플레이, 실제 마우스와 키 입력, 전체 화면 전환(에디터에서는 동작하지 않음)
- 음량은 값 저장과 `AudioListener` 적용까지만 확인했다. 게임에 아직 소리가 없다.
- 게임 중에 메뉴로 돌아가는 버튼이 없다. 요청 범위 밖이라 넣지 않았다.
- 글자는 영어다. 한글 폰트가 아직 없다는 `KitchenHud`의 기존 판단을 따랐다. 제목 `BURGER CO-OP`은 게임명이 미정이라 임시다.
- `Assets/Scenes/ResultScene.unity`는 이번 흐름과 연결하지 않았다.

## 2026-11-07 주문 자동 생성과 하단 주문서

### 구현
- 주문서 대기열과 ORDER 장소를 없앴다. 이제 주문이 자동으로 생긴다. 시작하자마자 1개, 이후 5초마다 1개씩 최대 4개까지 생긴다(진행 중 포함). 4개가 차 있는 동안은 타이머가 돌지 않고, 3개가 되면 그때부터 5초 뒤에 새 주문이 생긴다. (`GameManager.Update`, `KitchenState.TryAddOrder`)
- `KitchenSettings`: `ticketInterval`를 `orderInterval`(5)로, `initialTickets`를 `initialOrders`(1)로 바꾸고 `FormerlySerializedAs`를 붙였다. `maxActiveOrders`는 4로, `maxPendingTickets`는 제거했다(접속 해시에서도 뺐다).
- 스냅샷에서 Tickets를 빼서 `ProtocolVersion`을 4로 올렸다. `StationId.Order = 0`은 번호가 밀리지 않도록 남겨 두었고 쓰지 않는다.
- 새 `Kitchen/OrderRail.cs`는 주문서를 화면 하단에 오래된 순으로 왼쪽부터 놓는다. 주문 Id 목록을 이전과 비교해서 동작하므로 클라이언트도 스냅샷만으로 같은 연출이 나온다.
  - 새 주문: 미니게임 중이 아니면 왼쪽에 작게 떴다가 하단 자기 칸으로 들어가고, 미니게임 중이면 자기 칸에서 바로 튀어나온다.
  - 서빙: 오른쪽으로 날아가 사라지고 남은 주문서가 빈칸을 메운다. 계산서(`ReceiptPopup`)는 그대로다.
- `OrderStation.cs`, `OrderTicketPopup.cs`를 삭제했다. `Main.unity`에서 `Station_Order`와 `OrderTicketPopup` 2개(Canvas 아래, 루트의 빈 오브젝트)를 지우고 Canvas에 `OrderRail`을 추가했다. 위치는 `MiniGameContainer` 뒤, `ReceiptPopup` 앞이다.
- 하단 주문서에 가리지 않도록 `PromptText`를 y=300으로, `HintText`를 y=255로 올렸다.
- HUD의 `TICKETS WAITING n`을 `ORDERS n/max`로 바꿨다.
- 테스트 수정: `KitchenRulesTests`는 주문을 직접 추가하도록 바꾸고 한도와 서빙 후 빈자리 테스트로 교체했다. `NetworkE2E`에서는 ORDER 장소 단계를 지웠다.
- 문서: `README.md`, `MULTIPLAYER_PLAN.md`, `AGENTS.md`의 주문서 받기 설명을 고쳤다.

### 확인한 것
- 컴파일 오류 0, 경고 0
- 혼자 하기 플레이 모드: 주문 생성 시각 0, 5, 10, 15초, 4개에서 멈춤. 33.27초에 서빙해 3개가 되었고 38.27초에 새 주문이 생겼다. 화면 캡처로 하단 배치, 빈칸 메우기, 오른쪽 퇴장, 계산서를 확인했다.

### 확인하지 못한 것, 알려진 문제
- 사용자 요청으로 이후 테스트는 사용자가 한다. 왼쪽 등장에서 하단으로 들어가는 중간 모습, 미니게임 중 추가, HUD 글자 위치 변경 후 화면, 단위 테스트와 `Tools/Network Test`는 실행하지 않았다.
- 하단 주문서는 진행 상태(번, 패티 완료 여부)를 보여주지 않는다. 진행 상태는 기존처럼 오른쪽 위 목록에 나온다.
- 미니게임 화면과 하단 주문서가 겹칠 수 있다(요청대로 미니게임 중에도 하단에 쌓인다).

## 2026-11-07 하단 주문서는 제목만 보이게

### 구현
- 하단 주문서는 제목 줄(이름, 굽기, 번호)만 화면 안에 보이고, 가격과 재료 목록은 화면 아래 밖으로 나간다. 왼쪽에 처음 뜰 때는 전체가 보이고, 하단으로 들어가면서 몸통이 화면 밖으로 내려간다.
- `OrderTicketView.HeaderHeight`를 추가했다. 주문서 위쪽 가장자리부터 제목 아래쪽까지의 높이를 실제 배치 결과로 재므로 제목이 두 줄이어도 맞는다.
- `OrderRail`: 피벗을 위쪽 가장자리로 바꾸고, 칸의 y를 `HeaderHeight * railScale + peekPadding`으로 두었다. `bottomMargin`을 `peekPadding`(8)으로 바꿨고, `railScale`은 0.8, `slotSpacing`은 310, `introPosition`은 (-760, 700)이다. 씬의 컴포넌트 값도 같이 맞췄다.
- `Main.unity`: 지난번에 올렸던 `PromptText`를 y=150으로, `HintText`를 y=105로 다시 내렸다.

### 확인한 것
- 컴파일 오류 0, 경고 0

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트하기로 해서 실행하지 않았다. 제목이 화면 아래 가장자리에 딱 맞게 보이는지, 안내 글자와 겹치지 않는지는 확인이 필요하다. 조정은 `OrderRail`의 `peekPadding`과 `railScale`로 한다.

## 2026-11-07 하단 주문서 보이는 높이 통일

### 구현
- 제목 길이에 따라 한 줄, 두 줄로 바뀌어 보이는 높이가 달랐다. 이제 모든 주문서가 같은 높이만큼 보인다.
- `OrderRail.MeasurePeekHeight`: 판이 시작될 때 메뉴의 모든 레시피를 화면 밖의 임시 주문서에 한 번씩 채워 보고, 가장 높은 제목을 기준으로 삼는다(`높이 * railScale + peekPadding`). 슬롯별 높이(`Slot.Peek`)는 지웠다.
- 제목이 끝난 뒤로 더 보이도록 `peekPadding`을 8에서 24로 올렸다(씬 값 포함). 제목이 한 줄인 주문서는 그 아래 가격 줄 일부가 함께 보일 수 있다.
- 보이는 높이가 늘어나서 `PromptText`를 y=175로, `HintText`를 y=130으로 올렸다.

### 확인한 것
- 컴파일 오류 0, 경고 0

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다.

## 2026-11-07 제목 칸 두 줄 고정, 미니게임을 주문서 위로

### 구현
- `OrderTicketView.FixTitleToTwoLines`: 폰트를 정한 뒤 두 줄 문자열의 높이를 재고, 제목의 `LayoutElement.minHeight`로 고정한다. 그래서 짧은 제목도 두 줄 높이를 차지한다(가운데 정렬). 프리팹은 바꾸지 않았다. 쌓기 미니게임 오른쪽의 전체 주문서(`SideOrderPanel`)도 같은 프리팹이라 함께 적용된다.
- 이제 모든 주문서의 제목 높이가 같다. `OrderRail.MeasurePeekHeight`는 그대로 두어도 같은 값을 낸다.
- `Main.unity`: `OrderRail`을 `MiniGameContainer` 앞(형제 7번)으로 옮겼다. 같은 Canvas에서는 뒤의 형제가 위에 그려지므로, 미니게임 화면이 하단 주문서 위에 그려진다. 옆 주문서와 계산서는 미니게임보다 위에 그려지는 기존 순서를 유지했다.

### 확인한 것
- 컴파일 오류 0, 경고 0

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다.

## 2026-11-07 주방 배치 수정 (예시.png)

### 구현
- `KitchenTilemapBuilder.Layout`을 `Assets/Art/BackGround/예시.png` 시안에 맞췄다. 나머지 칸은 그대로다.
  - 번 나누기(`tile_cut_bun`)를 맨 윗줄 11번 칸에서 1번 칸(도마 왼쪽)으로 옮겼다. `Station_Bun` 위치는 (-8, 4.875)이다.
  - 서빙 창구를 한 칸 내려 위에서 4~5번 줄(0부터 셈)에 두었다. 소스 아래에 벽 한 칸이 생긴다. `Station_Serve` 위치는 (9, 0.375)이다.
  - 예전 배치에서 빠졌던 접시 반환(`tile_plates_return`, 코드 `r`)을 서빙 창구 바로 아래 6번 줄에 다시 넣었다. 장소 기능은 없고 그림과 충돌만 있다.
- 지난 작업에서 ORDER 장소를 없앴는데 빌더에 `Station_Order` 위치가 남아 있어 실행 때마다 오류가 났다. 해당 항목과 `StationWithoutTile`을 지웠고, 라벨은 항상 끈다.
- `Tools/Kitchen/Build Tilemap`을 실행해 `Main.unity`를 다시 만들고 저장했다.

### 확인한 것
- 컴파일 오류 0, 빌드 메뉴 실행 중 오류와 경고 0. 장소 위치가 의도한 값으로 옮겨진 것을 확인했다.

### 확인하지 못한 것
- 플레이 화면과 상호작용 거리(번 나누기가 벽 모서리에 있어 닿기 쉬운지)는 사용자가 테스트한다.

## 2026-11-07 주방 배치 추가 수정

### 구현 (`KitchenTilemapBuilder.Layout`)
- 번 나누기 바로 오른쪽에 붙어 있던 도마 1칸을 벽으로 바꿨다. 도마는 2칸이 되었고, `Station_Prep`을 두 칸의 가운데(-5.5, 4.875)로 옮겼다.
- 왼쪽 창고 5개(토마토, 고기, 번, 양상추, 치즈)를 2칸 내렸다(2~6번 줄에서 4~8번 줄로). 바로 아래에 있던 쓰레기통도 겹치지 않도록 같이 2칸 내려 9번 줄에 두었다.
- 접시 반환을 1칸 내려 7번 줄에 두었다. 서빙 창구(4~5번 줄)와의 사이에 벽이 한 칸 생긴다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`를 저장했다.

### 확인한 것
- 컴파일 오류 0, 빌드 메뉴 실행 중 오류와 경고 0

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다.

## 2026-11-07 창고 1칸 올림

- 왼쪽 창고 5개를 1칸 올렸다(4~8번 줄에서 3~7번 줄로). 쓰레기통은 9번 줄에 그대로 두어, 치즈 창고와 쓰레기통 사이에 벽이 한 칸 있다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`를 저장했다. 컴파일 오류와 빌드 중 오류는 0이다. 플레이 화면은 사용자가 테스트한다.

## 2026-11-07 창고에서 번 집기

### 구현
- 재료를 창고에서 옮겨야 작업할 수 있는 구조의 첫 단계로 번만 구현했다. 나머지 재료는 다음 작업에서 한다.
- 키: E는 창고에서 집고 내려놓기, Space는 지금처럼 장소 상호작용이다.
- 새 파일
  - `Kitchen/CarryItem.cs`: 들고 다니는 물건(None, Bun). 위치 메시지에 실리므로 값은 뒤에만 추가한다.
  - `Kitchen/ItemStorage.cs`: 창고 한 칸. 빈손이면 집고, 같은 물건을 들고 있으면 내려놓고, 다른 물건이면 "HANDS FULL"을 알린다. 재고는 무한이다.
  - `Kitchen/HeldItemIcon.cs`: 머리 위 아이콘. 지금은 번 색 동그라미이고, 인스펙터 `looks`의 스프라이트 칸에 이미지를 넣으면 그 이미지를 쓴다.
- `PlayerAvatar.Held`, `SetHeld`, `HeldChanged`를 추가했다. 든 물건은 플레이어 각자의 상태라 호스트의 `KitchenState`에 넣지 않았다.
- `PlayerInteractor`: E 입력과 가장 가까운 창고(`StorageTarget`)를 추가했다.
- `Station.PlayerReason`을 추가했다. 주방 규칙을 먼저 검사한 뒤에 본다. `MiniGameStation`은 번을 들고 있지 않으면 번 자르기를 막는다("NEED A BUN - PRESS E AT BUN STORAGE"). 미니게임이 실제로 열릴 때 번을 쓰고, 호스트가 거절하면 번은 남는다.
- HUD: 창고 근처에서 `[E] TAKE BUN` 또는 `[E] PUT BACK BUN`을 띄운다. 안내 문구에 `E PICK UP`을 추가했다.
- 네트워크: 위치 메시지에 든 물건 1바이트를 추가해 상대 머리 위에도 아이콘이 보인다. 모르는 값은 빈손으로 처리한다. `ProtocolVersion`을 5로 올렸다.
- `KitchenTilemapBuilder`: `Storage_Bun` 위치 (-9, -0.125)를 추가했다. Body, Label 자식이 없는 오브젝트도 처리하도록 바꿨다.
- 씬, 프리팹: `Stations/Storage_Bun`을 추가했다. `Player.prefab`에 `HeldItemIcon`을 붙였고, 씬의 Player는 이 프리팹의 인스턴스라 같이 적용된다.
- `NetworkE2E`의 번 장소 상호작용 앞에 `SetHeld(CarryItem.Bun)`을 넣었다(실행하지 않음).

### 확인한 것
- 컴파일 오류 0, 경고 0

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다. 아이콘 크기와 높이는 `HeldItemIcon`의 `size`(0.4)와 `height`(0.75)로 조정한다.
- 번을 든 채 다른 장소(패티 등)를 쓰는 것은 막지 않았다. 다음 재료 작업 때 규칙을 정해야 한다.

## 2026-11-07 번 창고 아이콘

- 새 `Kitchen/ItemIconArt.cs`: 아이콘 이미지가 없어 16x12 픽셀 번(윗빵, 깨, 아랫빵)을 코드로 그린다. 물건별로 한 번만 만들어 같이 쓴다.
- `ItemStorage`: 창고 칸 위에 그 물건 아이콘을 띄운다(`icon` 스프라이트 칸이 비어 있으면 기본 아이콘). 창고가 세로로 붙어 있어, 윗칸 창고에 겹치지 않도록 기본 높이를 0.2로 두었다. 크기는 `iconSize`(0.5)로 조정한다.
- `HeldItemIcon`: 머리 위 아이콘도 동그라미 대신 같은 번 그림을 쓴다. 지정한 이미지 > 기본 아이콘 > 색 동그라미 순이다.
- 컴파일 오류 0, 경고 0. 플레이 화면은 사용자가 테스트한다.

## 2026-11-07 물건 아이콘 이미지

- 코드로 그리던 번 아이콘(`ItemIconArt.cs`)을 지우고, 픽셀 이미지 파일로 만들어 `Assets/Art/Icons/`에 넣었다. 가져오기 설정은 Sprite, Point 필터, 압축 없음, PPU 16이다.
  - 지금 쓰는 것: `icon_bun.png`(16x12). `Storage_Bun`의 `icon`과 `Player.prefab`의 `HeldItemIcon.looks`(Bun)에 연결했다.
  - 다음 작업용으로 미리 그린 것: `icon_meat`, `icon_veggie`(양상추 + 토마토), `icon_plate`, `icon_plate_dirty`, `icon_burger`(모두 16x16).
- `ItemStorage`는 `icon`이 비어 있으면 창고 아이콘을 띄우지 않는다. `HeldItemIcon`은 스프라이트가 비어 있으면 색 동그라미를 대신 그린다.
- 컴파일 오류 0. 플레이 화면은 사용자가 테스트한다.

## 2026-11-07 창고 4칸, 고기와 야채 집기, 아이콘 키우기

### 구현
- 배치: 왼쪽 벽 창고 중 위에서 2번째(갈색 고기 타일 `b`)를 지우고, 아래 창고들을 1칸씩 올렸다. 창고는 3~6번 줄(0부터 셈)의 4칸이다. 7~8번 줄은 벽이고, 쓰레기통은 9번 줄에 그대로 있다. 타일 그림은 바꾸지 않았다.
- 창고 4칸의 아이콘과 물건은 위에서부터 고기(`Storage_Meat`), 번(`Storage_Bun`), 야채(`Storage_Veggie_1`), 야채(`Storage_Veggie_2`)이다. 위치는 `KitchenTilemapBuilder.StationPositions`에 있다.
- `CarryItem`에 `Meat = 2`, `Veggie = 3`을 추가했다. 집고 내려놓기와 머리 위 아이콘(`Player.prefab`의 `HeldItemIcon.looks`)까지만 했고, 고기와 야채를 쓰는 규칙은 다음 작업에서 한다.
- 아이콘 키우기: `ItemStorage.SetHighlighted`, `CanTake`(빈손일 때만 true)를 추가했다. `PlayerInteractor`가 가장 가까운 창고에만 켜고, 대상이 바뀌거나 막히면 끈다. 켜지면 아이콘이 `highlightScale`(1.5)배까지 부드럽게 커진다. 상대 캐릭터는 입력 컴포넌트가 꺼져 있어 내 캐릭터 기준으로만 커진다.
- 네트워크: 든 물건은 이미 한 바이트로 보내고 모르는 값은 빈손으로 처리하므로 메시지 형식은 같다. `ProtocolVersion`은 올리지 않았다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`를 저장했다.

### 확인한 것
- 컴파일 오류 0, 빌드 메뉴 오류 0. 창고 4개의 위치, 물건, 아이콘 연결을 확인했다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다. 창고가 세로로 붙어 있어서, 아이콘을 키웠을 때 윗칸 아이콘과 겹치는지 확인이 필요하다. 겹치면 `highlightScale`이나 `iconSize`를 줄인다.

## 2026-11-07 창고 아이콘 가운데 정렬, 같은 물건 창고 함께 커지기

- 창고 타일(32x48)은 칸보다 반 칸 높고 아랫줄 타일이 아래쪽을 가린다. 그래서 보이는 면의 가운데는 칸 중심보다 0.5 위다. `ItemStorage.iconHeight` 기본값과 씬 창고 4개의 값을 0.5로 바꿨다. 임시 아이콘을 둔 카메라 렌더(저장하지 않음)로 네 칸 모두 타일 가운데에 오는 것을 확인했다.
- `PlayerInteractor.SetStorageTarget`: 집을 수 있으면 대상 창고와 같은 물건을 꺼내는 창고를 모두 키운다. 야채 창고 두 칸이 함께 커진다.
- 컴파일 오류 0. 플레이 화면은 사용자가 테스트한다.

## 2026-11-07 야채를 들어야 다지기, 다지기 1인분 단일 진행

### 구현
- 다지기 장소(`MiniGameStation`, Kind.Prep)는 야채를 들고 있어야 Space가 활성화된다. 빈손이면 "NEED VEGGIES - PRESS E AT VEGGIE STORAGE"가 뜬다. 번 자르기와 같은 `PlayerReason` 방식이다.
- 미니게임이 열리면 손의 야채를 쓴다. 다 다지기 전에 Esc로 나가면 다진 것 없이 나가고 야채는 손에 돌아온다.
- `KitchenRules`: 손질 세션의 인분 수를 모자란 만큼(최대 4)에서 항상 1(`PrepServingsPerChop`)로 바꿨다. 가득 찼을 때 "VEGGIES ARE FULL"은 그대로다.
- `PrepChopLogic`은 인분 수 인자를 없애고 `pressesPerServing`번 누르면 끝나는 1인분 고정 로직이 됐다. `PrepChopMiniGame`의 `SetServings`, `ServingsDone`, `ProgressChanged`와 `PrepChopSettings.defaultServings`를 지웠다. 결과 값은 항상 1인분이다.
- `PrepChopView`의 진행 게이지(`progressBar`)와 "n / 4" 숫자(`countText`)를 지우고, 프리팹에서 `ProgressBarBg`, `ServingCount` 오브젝트를 삭제했다. 채소가 쪼개지는 칼질 연출과 안내 문구 깜빡임은 그대로다.
- `KitchenRulesTests.SinkAndBoardAllowOnePlayerAtATime`의 손질 인분 기대값을 4에서 1로 바꿨다.

### 확인한 것
- 컴파일 오류 0, 경고 0.

### 확인하지 못한 것
- 플레이 화면과 테스트 실행은 사용자가 한다. 게이지를 지운 자리에 빈 공간이 남는지 화면 확인이 필요하다.
- 네트워크 메시지 형식은 바뀌지 않아 `ProtocolVersion`은 그대로다.

## 2026-11-07 손질한 재료 운반, 중앙 전달대, 쌓기대

### 구현
- 물건 추가: `CarryItem`에 `CutBun`(4), `ChoppedVeggie`(5), `CookedPatty`(6)를 뒤에 추가했다. 아이콘 `icon_bun_cut`, `icon_veggie_chopped`, `icon_patty_cooked`(16x16)를 `Assets/Art/Icons`에 그렸다.
- 아이콘 표: `ItemIconSet`(`Assets/Data/Kitchen/ItemIconSet.asset`)에 물건별 그림을 모았다. 머리 위 아이콘(`HeldItemIcon`), 전달대, 쌓기대가 같이 쓴다. `HeldItemIcon.looks`는 없앴다.
- 손은 한 번에 1개만 든다.
- 미니게임 조건과 결과(`MiniGameStation`):
  - 번 자르기는 번, 패티 굽기는 고기, 다지기는 야채가 필요하다. 미니게임이 열리면 그 재료를 쓴다.
  - 끝까지 하면 손에 자른 번 / 구운 패티 / 다진 야채가 들어온다.
  - 다지기를 Esc로 나가면 야채가 돌아온다.
- 중앙 전달대(`PassSlot`, `Pass_0`/`Pass_1`): 가운데 기둥 p, i 칸이다. 칸마다 아무 물건이나 1개를 E로 놓거나 집는다. 두 칸이 다 차면 "PASS IS FULL"이다. 놓인 물건은 칸 위에 아이콘으로 보인다.
- 쌓기대(`StackTray`, 쌓기 조리대 위치):
  - 자른 번, 다진 야채, 구운 패티를 하나씩 E로 놓는다. 놓인 것은 진하게, 없는 것은 흐리게 세 아이콘이 나란히 보인다.
  - 셋이 다 놓여야 쌓기 Space가 활성화된다. 쌓기를 시작하면 쌓기대가 비고, 도중에 나가면 돌아온다.
  - 쌓기대에서 되집기는 없다.
- 공용 상태: 전달대와 쌓기대는 `KitchenState`(호스트)에 두고 스냅샷으로 맞춘다.
  - 명령: `TryPlaceOnPass`, `TryTakeFromPass`, `TryPlaceOnTray`
  - 판정: `KitchenRules.UseSpot(ItemSpot, held)`
  - 칸 수는 `KitchenSettings.passSlotCount`(2)이고 접속 해시에 들어간다.
- 공용 다진 채소 개수(`PrepServings`, `maxPrepServings`, `startPrepServings`, `Order.PrepReserved`, HUD의 VEGGIES)는 물건이 대신하므로 지웠다. 쌓기 선점은 접시와 쌓기대 재료를 가져간다(`Order.TrayReserved`).
- 네트워크: `ItemRequest`(9), `ItemResponse`(10)를 추가하고 스냅샷 형식을 바꿨다. `ProtocolVersion`은 6이다. 클라이언트는 응답을 받은 뒤에 손의 물건을 바꾸고, 기다리는 동안은 E와 Space를 받지 않는다.
- E 대상: `IItemSpot`(창고, 전달대, 쌓기대 공통)을 만들어 `PlayerInteractor`가 가장 가까운 자리를 고른다. 아이콘 크기 조절은 `SpotIcon`이 맡는다. 쌓기대처럼 장소와 겹치면 HUD에 `[E] ...`와 `[SPACE] ...`를 나란히 띄운다.
- 테스트 코드: 새 생성자와 쌓기대에 맞췄고, 전달대와 쌓기대 테스트(`PassHoldsOneItemPerSlot`, `StackNeedsFullTray`)를 추가했다. 실행은 안 했다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`를 저장했다.

### 확인한 것
- 컴파일 오류 0, 빌드 메뉴 오류 0. 전달대 두 칸, 쌓기대 위치, 아이콘 표 연결을 확인했다.

### 확인하지 못한 것
- 플레이 화면과 테스트 실행은 사용자가 한다.
- 새 아이콘 3개의 생김새, 쌓기대 아이콘 3개가 조리대 위에서 보기 좋은지, 전달대 두 칸의 E 거리 판정은 화면 확인이 필요하다.
- 번/패티 별점은 지금처럼 주문에 바로 기록된다. 자른 번과 구운 패티 물건은 별점을 들고 다니지 않는다.
- 들고 있는 손질 재료를 버릴 곳(쓰레기통)은 아직 없다.

## 2026-11-07 패티 별 1개 이하면 폐기

- `KitchenSettings.minPattyStars`(기본 2)를 추가했다. 패티 굽기 별이 이보다 적으면 패티를 버린다. 접속 해시에 넣어 양쪽 기준이 같게 했다.
- 호스트(`KitchenRules.Complete`): 기준 미만이면 패티 단계를 끝내지 않고 선점만 푼다(`ReleaseClaim`). 주문은 다시 패티를 기다리고, "PATTY RUINED - GRILL A NEW ONE"을 띄운다. 기준 판정은 `KitchenRules.IsRuinedPatty` 하나로 양쪽이 같이 쓴다.
- 손(`MiniGameStation`): 기준 미만이면 구운 패티를 주지 않는다. 고기는 이미 썼으므로 빈손이 되고, 고기를 다시 받아 새로 구워야 한다. `RunStep`의 결과물은 결과에 따라 정하도록 바꿨다(번은 항상 자른 번).
- 별 기준: 레어(1라운드)와 미디엄(2라운드)은 모든 라운드를 실패해 0개일 때, 웰던(3라운드)은 1라운드 이하로 성공했을 때 버려진다.
- 테스트 `RuinedPattyMustBeGrilledAgain`을 추가했다(실행 안 함). 컴파일 오류 0. 플레이 테스트는 사용자가 한다.

## 2026-11-07 들고 있는 재료의 목적지에 초록 테두리

- 내 캐릭터가 물건을 들고 있으면 그 물건을 가져갈 장소 타일에 깜빡이는 초록 테두리를 띄운다.
  - 번은 번 자르기, 고기는 패티 굽기, 야채는 다지기로 간다.
  - 자른 번, 다진 야채, 구운 패티는 쌓기대로 간다. 그 재료가 아직 쌓기대에 없을 때만 띄운다.
- 목적지가 모두 가운데 벽 건너편이면 빈 전달대 칸도 같이 띄운다. 예를 들어 왼쪽에서 고기를 들면 패티 굽기와 전달대가 뜬다. 벽 위치는 전달대들의 x 평균이다.
- 새 인터페이스 `IItemDestination`(`Accepts`, `IsRelay`)은 `MiniGameStation`, `StackTray`, `PassSlot`이 구현한다.
- 새 컴포넌트 `DestinationOutline`이 1x1 스프라이트 4개로 테두리를 그린다. `PlayerInteractor`가 매 프레임 `ShowFor`를 부르고, 미니게임 중이거나 꺼질 때는 모두 끈다. 상대 캐릭터는 입력 컴포넌트가 꺼져 있어 내 기준으로만 뜬다.
- `Main.unity`: `Station_Bun`, `Station_Prep`, `Station_Patty`, `StackTray`, `Pass_0`, `Pass_1`에 붙였다.
  - 윗줄 조리대는 size (칸 수, 1.25), offset (0, 0.125)이다.
  - 전달대는 size (1, 1), offset (0, 0.5)이다.
- 컴파일 오류 0. 테두리 위치와 두께는 화면 확인이 필요하다(플레이 테스트는 사용자가 한다).

## 2026-11-08 미니게임 결과물이 조리대 위에 떠 있고 E로 집기, 버거를 들어야 서빙

### 구현
- 번 자르기, 패티 굽기, 다지기, 쌓기가 끝나면 결과물이 손에 바로 들어오지 않는다. 그 조리대 위에 떠 있고, 빈손으로 E를 눌러 집는다. 결과물은 자른 번, 구운 패티, 다진 야채, 버거이다.
- 떠 있는 결과물은 새 컴포넌트 `StationOutput`이 그린다. 타일 위에서 높이 0.06, 속도 2로 위아래로 움직이고, 집을 수 있으면 커진다. `Station_Bun`, `Station_Patty`, `Station_Prep`, `Station_Stack`에 붙였다. 쌓기는 쌓기대 아이콘 줄과 겹치지 않게 offset (0, 0)으로 두고, 나머지는 (0, 0.125)이다.
- 공용 상태: 결과물은 `KitchenState`의 결과물 칸(`OutputOf`, `SetOutput`, `TryTakeOutput`)에 있고 스냅샷으로 맞춘다. 누구든 집어 갈 수 있다. `ProtocolVersion`은 7이다.
- 규칙:
  - 결과물이 조리대에 남아 있으면 그 조리대를 쓸 수 없다("TAKE THE CUT BUN FIRST" 등).
  - 번, 패티, 쌓기 조리대도 한 번에 한 명만 쓴다("BUN IN USE" 등).
  - `ItemSpot`에 `BunOutput`~`StackOutput`(1~4)을 추가하고, 전달대는 `Pass0 = 16`부터로 옮겼다.
  - 망친 패티는 결과물이 없다.
- `CarryItem.Burger = 7`을 추가하고 `ItemIconSet`에 `icon_burger`를 넣었다. 물건 이름은 Unity 의존이 없는 `CarryItemNames`로 옮겼다(규칙 문구에서 쓰려고).
- 서빙(`ServeStation`): 버거를 들고 있어야 하고("NEED A BURGER - TAKE IT FROM THE STACK"), 내보내면 손이 빈다. 버거를 들면 서빙 창에 초록 테두리가 뜬다(size (1, 2), offset (0, 0.5)).
- `PlayerInteractor`: E 대상은 범위 안에서 지금 쓸 수 있는 자리를 먼저 고른다. 쌓기 조리대에서 쌓기대와 버거 칸이 겹치기 때문이다.
- 테스트: 헬퍼가 번과 패티 결과물을 집어 가게 고쳤다. `ProductWaitsOnStationUntilTaken`, `StackLeavesBurgerOnStation`을 추가했다(실행 안 함).

### 확인한 것
- 컴파일 오류 0. 씬의 결과물 컴포넌트 4개와 서빙 테두리, 버거 아이콘 연결을 확인했다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다. 떠 있는 위치와 크기, 쌓기 조리대에서 버거와 쌓기대 아이콘이 겹치지 않는지 확인이 필요하다.

## 2026-11-08 접시를 물건으로 운반: 반환구, 설거지, 쌓기대 접시 재고

### 구현
- `CarryItem`에 `DirtyPlate = 8`, `CleanPlate = 9`를 추가했다. 접시만 여러 장을 한 번에 든다(`CarryItemNames.IsStackable`). 손, 전달대 칸, 결과물 칸은 `ItemStack`(물건 + 개수)으로 바꿨다.
- 반환구:
  - 서빙하면 반환구(plates_return 타일, 새 컴포넌트 `PlateReturn`, (9, -2.125))에 더러운 접시가 1장씩 쌓인다.
  - 빈손으로 E를 누르면 전부 집고, 더러운 접시를 들고 E를 누르면 되돌린다.
- 전달대: 접시를 놓을 수 있고, 같은 종류의 접시는 한 칸에 합쳐진다. 집으면 칸의 전부를 가져간다.
- 설거지:
  - 더러운 접시를 들고 싱크대에서 Space를 누르면 든 수만큼 바로 시작하고, 손이 빈다.
  - 끝나면 닦은 수만큼 깨끗한 접시가 싱크대 위에 떠 있다(`Station_Dish`의 `StationOutput`, `ItemSpot.DishOutput`). E로 전부 집는다.
  - Esc로 나가면 다 닦은 접시만 싱크대에 남고, 덜 닦은 접시는 손에 돌아온다.
  - 호스트는 닦은 수를 0~64로 보정한다.
- 쌓기대: 깨끗한 접시를 E로 놓으면 전부 `CleanPlates` 재고에 들어간다. 쌓기를 시작하면 재고에서 1장을 쓴다. 재고가 없으면 "NO CLEAN PLATE ON THE STACK"이다.
- 접시 재고 UI:
  - 새 UI `PlateStockView`가 Canvas 오른쪽 아래(`PlateStock`)에 있다. 재고 수만큼 접시 아이콘을 가로로 늘어놓고, 위에 "STACK PLATES" 라벨이 있다.
  - HUD의 PLATES 숫자 줄은 빈 문자열로 바꿨다.
- 쌓아 그리기: 머리 위 아이콘, 전달대, 결과물, 반환구는 개수만큼 접시를 위로 겹쳐 그린다(새 헬퍼 `StackedIcon`, 최대 5장).
- 초록 테두리: 더러운 접시를 들면 싱크대에 초록 테두리가 뜬다(`Station_Dish`, size (2, 1.25), offset (0, 0.125)).
- 네트워크:
  - PlayerState, ItemRequest, ItemResponse, 스냅샷에 개수가 들어간다.
  - `ProtocolVersion`은 8이다.
- `ItemIconSet`에 `icon_plate_dirty`, `icon_plate`를 넣었다. `KitchenTilemapBuilder.StationPositions`에 `PlateReturn`을 추가했다.
- 테스트(실행 안 함):
  - `DirtyPlatesAreTakenAllAtOnceFromTheReturn`, `WashedPlatesWaitAtTheSinkAndStockTheTray`, `SamePlatesMergeOnThePass`를 추가했다.
  - E2E의 설거지 결과 값은 닦은 접시 1장으로 보낸다.

### 확인한 것
- 컴파일 오류와 경고 0.
- 씬에서 다음 연결을 확인했다: `PlateReturn`의 위치와 컴포넌트, 싱크대의 결과물과 테두리, `PlateStock`의 `PlateStockView`.

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다. 다음 위치와 크기는 화면에서 봐야 한다:
  - 반환구 접시 아이콘(높이 0.35)
  - 싱크대 위 접시
  - 오른쪽 아래 접시 아이콘(56px, 간격 6, 최대 12개)
- 시작 시 깨끗한 접시는 `startCleanPlates`만큼 쌓기대 재고에 있다.

## 2026-11-08 접시는 중앙 접시 전달대에, 접시 재고 UI를 겹쳐 쌓기로

### 구현
- 재료 전달대 두 칸 아래 타일에 접시 전달대를 만들었다(새 컴포넌트 `PlatePass`).
  - 깨끗한 접시는 `PlatePass_Clean`(n 타일, (0, 0.875))에 놓는다.
  - 더러운 접시는 `PlatePass_Dirty`(d 타일, (0, -0.125))에 놓는다.
  - 그 종류 접시를 들고 E를 누르면 전부 놓고, 이미 있으면 위에 쌓인다. 빈손으로 E를 누르면 전부 집는다.
- 재료 전달대(`PassSlot`)에는 이제 접시를 놓을 수 없다("PUT PLATES ON THE PLATE PASS").
- 초록 테두리: 접시의 목적지(싱크대, 쌓기대)가 벽 건너편이면 해당 접시 전달대가 뜬다(`IsRelay`).
- 공용 상태:
  - `KitchenState`에 `CleanPlatesOnPass`, `DirtyPlatesOnPass`를 추가했다. 명령은 `TryPlaceOnPlatePass`, `TryTakeFromPlatePass`이다.
  - `ItemSpot`에 `CleanPlatePass = 7`, `DirtyPlatePass = 8`을 추가했다.
  - 스냅샷에 두 값을 실어 보낸다. `ProtocolVersion`은 9이다.
- 접시 재고 UI(`PlateStockView`):
  - "STACK PLATES" 라벨을 지웠다.
  - 아이콘을 96px로 키우고, 옆으로 32px씩 비켜 겹쳐 쌓는다. 최대 16개까지 그린다.
- `KitchenTilemapBuilder.StationPositions`에 두 접시 전달대를 추가했다.
- 테스트: `SamePlatesMergeOnThePass`를 `PlatesGoOnTheirOwnPass`로 바꿨다(실행 안 함).

### 확인한 것
- 컴파일 오류와 경고 0. 씬의 두 접시 전달대와 테두리, 재고 UI 값을 저장했다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다. 접시 전달대 아이콘 높이(0.4)와 재고 UI의 겹침 정도는 화면에서 봐야 한다.

## 2026-11-08 Esc로 든 물건 내려놓기: 원래 집었던 곳, 막혔으면 그 이전 자리로

### 구현
- 걸어 다니며 물건을 들고 있을 때 Esc를 누르면 내려놓는다. 물건은 원래 집었던 곳으로 돌아간다.
  - 미니게임 중이거나 막 끝난 직후(`Session.IsBlocked`)에는 받지 않는다. 그때 Esc는 미니게임 나가기다.
- 물건 자취(새 `Core/ItemTrail.cs`):
  - 손은 든 물건이 거쳐 온 자리 목록(`PlayerAvatar.HeldTrail`)을 가진다.
  - 공용 자리에 놓으면 호스트의 `KitchenRules`가 그 자리에 자취를 기억해 두고, 집은 사람의 손에 이어 준다.
  - 예: 창고 -> 전달대 0 -> 상대 손이면 자취는 [Storage, Pass0]이다.
  - 같은 자리를 다시 거치면 고리를 잘라 낸다. 최대 길이는 8이다.
- 되돌리기(`KitchenRules.ReturnItem`):
  - 가장 최근 자리부터 시도하고, 막혀 있으면 그 이전 자리로 보낸다. 창고(`ItemSpot.Storage = 15`)까지 가면 손만 비운다.
  - 하나도 받을 곳이 없으면 손에 두고 "CAN'T PUT IT BACK - SPOT TAKEN"을 띄운다.
  - 자리별로 받는 조건:
    - 재료 전달대: 빈 칸이면 받는다.
    - 접시 전달대와 반환구: 같은 종류의 접시면 받는다.
    - 조리대 결과물 칸: 칸이 비었거나 같은 접시가 있으면 받는다(`KitchenState.TryReturnOutput`). 그 조리대에서 미니게임이 진행 중이면 받지 않는다.
  - 창고에서 바로 꺼낸 물건은 요청 없이 로컬에서 손만 비운다.
- 설거지와 다지기를 Esc로 나가 손에 돌려받은 접시나 야채는 원래 자취를 유지한다.
- 네트워크:
  - `ItemRequest`에 모드(`ItemRequestMode` UseSpot/PutBack)와 자취를 실었다. `ItemResponse`에도 자취를 실었다.
  - `IKitchenCommands`에 `ReturnItem`을 추가하고, `UseSpot`에 자취 인자를 추가했다.
  - `ProtocolVersion`은 10이다.
- HUD 안내 줄에 "ESC PUT BACK"을 추가했다.
- 테스트 3개를 추가했다(실행 안 함): `PutBackReturnsToWhereItWasTaken`, `PutBackFallsBackToThePreviousSpot`, `PutBackKeepsItemWhenEverySpotIsTaken`.

### 확인한 것
- 컴파일 오류와 경고 0.

### 확인하지 못한 것
- 플레이 동작은 사용자가 테스트한다. 특히 미니게임에서 Esc로 나오는 순간 같은 Esc로 물건이 내려놓이지 않는지 확인이 필요하다.

## 2026-11-08 미니게임 화면 도트 그림

### 구현
- 미니게임 5종(번 자르기, 패티 굽기, 다지기, 쌓기, 설거지)의 단색 네모와 기본 동그라미를 도트 그림으로 바꿨다.
- 그림 44장은 `Assets/Art/MiniGames/{Common,Bun,Patty,Prep,Stack,Dish}/`에 있다.
  - 그림 1px이 화면 4px이다. 그림 크기는 기존 UI 칸 크기 / 4라서 레이아웃은 그대로다.
  - 가져오기 설정: Sprite, Point 필터, 압축 없음, 밉맵 끔, PPU 25. PPU 25는 9-slice 테두리도 4배로 보이게 하려는 값이다.
  - 9-slice 테두리: `bar_bg` 2px, 싱크대 `basin_rim` 6px, 물 `basin_water` 4px(Tiled로 물결 반복).
  - 그림은 Python 스크립트로 찍어 만들었다(외곽선 1px, 왼쪽 위 밝음, 오른쪽 아래 어두움).
- 번 자르기:
  - 도마 한 장, 손잡이, 통 번(깨), 칼을 그렸다. 기존 `Surface`, `Grain1~3`은 도마 그림에 포함돼 껐다.
  - 자른 반쪽은 늘어나 보이지 않게 `BunLeft`/`BunRight`를 Mask로 바꿨다. 안에 통 번 그림(`Art`)을 원래 자리에 두고 잘라 보인다.
  - 코드: `BunGaugeView.bunLeftArt`/`bunRightArt`, `PlaceArt`를 추가했다.
- 패티 굽기: 그릴판, 패티, 게이지 원판, 존, 안쪽 원, 바늘, 라운드 점을 그렸다.
  - 패티는 회색 음영 그림이고, 기존처럼 코드가 생고기, 익음, 탐 색을 곱한다.
- 다지기: 도마 테두리와 판, 양상추, 피클, 양파, 칼날과 손잡이를 그렸다.
  - `PrepChopView.spritesHaveColor`(기본 켬)를 추가했다. 켜면 조각과 부스러기에 재료 대표색 대신 흰색(그림 제 색)을 쓰고 밝기만 흔든다.
- 쌓기:
  - 위에서 본 접시, 아래 번(빵 속), 윗번, 재료 8종(피클 여러 장, 그릴 자국 패티, 양상추, 양파링, 치즈, 케첩, 머스타드)을 그렸다.
  - 슬롯의 `stackSprite`와 버튼 아이콘에 넣고 `stackColor`는 흰색으로 바꿨다. 재료 칸 배경, 드롭 영역 점선 원, 시간 바도 바꿨다.
- 설거지: 싱크대 테두리, 물, 접시와 안쪽, 얼룩 3종(흰 그림에 기존 갈색이 곱해짐), 스펀지, 거품, 진행 바를 그렸다.
- 공통: 결과 별, 진행/시간 바 배경과 채움(흰 그림에 기존 바 색이 곱해짐).
- 그대로 둔 것: 화면 뒤의 반투명 어두운 막, 글자.

### 확인한 것
- 컴파일 오류와 경고 0. 5개 프리팹을 저장했다.
- 그림 미리보기 시트를 직접 보고 번 윗면의 어색한 반짝임 띠를 고쳤다.

### 확인하지 못한 것
- 실제 미니게임 화면은 사용자가 테스트한다. 다음을 봐야 한다:
  - 번 반쪽 Mask의 잘림 위치
  - 다지기 칼 손잡이 위치
  - 쌓기 재료가 겹칠 때 크기 차이
- 그림은 Python으로 만든 임시 도트다. 나중에 직접 그린 그림으로 바꿀 때는 같은 경로의 PNG만 덮어쓰면 된다.

## 2026-11-08 번 자르기: 번을 옆모습으로

### 구현
- 번 자르기의 번 그림을 위에서 본 모습에서 옆모습으로 바꿨다(`Art/MiniGames/Bun/bun.png`, 70x50).
  - 위는 깨가 박힌 둥근 돔이고, 아래는 납작하며 바닥 띠는 덜 구워져 밝다.
- `BunMiniGame.prefab`의 크기:
  - 번 280x200: `BunWhole`, 반쪽 안의 `Art`
  - 반쪽 `BunLeft`/`BunRight`의 처음 크기: 140x200
- 번 높이가 낮아져 칼 높이를 맞췄다.
  - `knifeHoverY`: 240에서 200으로. 칼끝이 번 바로 위다.
  - `knifeEndY`: -65에서 -20으로. 칼끝이 번 바닥 아래까지 내려간다.
- 자르는 방식은 그대로다. 칼이 위에서 내려와 좌우로 갈라진다.

### 확인한 것
- 컴파일 오류와 경고 0. 그림 미리보기를 확인했다.

### 확인하지 못한 것
- 화면에서 칼과 번의 높이가 맞는지는 사용자가 테스트한다.

## 2026-11-08 번 자르기: 옆모습 번을 세워서 자르기

### 구현
- 옆모습 번 그림을 시계 방향으로 90도 돌려 세웠다(`Art/MiniGames/Bun/bun.png`, 50x70). 돔이 오른쪽, 바닥이 왼쪽이다.
  - 칼이 위에서 세로로 내려와 가르면 오른쪽이 윗빵, 왼쪽이 아랫빵으로 나뉜다.
  - 그림 스크립트에 `rotate_cw`를 추가했다.
- `BunMiniGame.prefab`의 크기:
  - 번 200x280: `BunWhole`, 반쪽 안의 `Art`
  - 반쪽 `BunLeft`/`BunRight`의 처음 크기: 100x280
- 칼 높이는 번 높이 280에 맞던 원래 값(`knifeHoverY` 240, `knifeEndY` -65)으로 되돌렸다.

### 확인한 것
- 컴파일 오류와 경고 0.

### 확인하지 못한 것
- 화면은 사용자가 테스트한다. 그림을 회전해서 빛이 오른쪽 위에서 들어온다. 어색하면 다시 그린다.

## 2026-11-08 미니게임 도트 해상도 낮추기, 번을 더 빵답게

### 구현
- 미니게임 도트 그림 44장을 절반 해상도로 다시 그렸다. 그림 1px이 화면 8px이다(전에는 4px).
  - 그림 크기는 UI 칸 / 8이다. 예: 번 25x35, 그릴판 100x75.
  - 가져오기 PPU는 12.5다.
  - 9-slice 테두리: `bar_bg` 1px, `basin_rim` 3px, `basin_water` 2px.
  - 나뭇결, 깨, 고기 결, 얼룩 같은 잔무늬를 줄였다.
- 번 자르기의 번(세운 옆모습)을 처음부터 다시 그렸다. 회전으로 만들지 않았다.
  - 오른쪽 돔은 가운데가 밝고 가장자리로 갈수록 진하게 구워진 색이다.
  - 왼쪽 위에 윤기 점이 있고 깨가 박혀 있다.
  - 왼쪽 바닥은 밝은 속살색 띠다.
- 그림 스크립트는 scratchpad의 `art2.py`다. 파일 이름이 같아 프리팹 연결은 그대로다.

### 확인한 것
- 컴파일 오류와 경고 0. 그림 미리보기 시트를 확인했다.

### 확인하지 못한 것
- 실제 미니게임 화면은 사용자가 테스트한다.

## 2026-11-08 주방 씬 디버그용 영어 텍스트 삭제

### 구현
- 골드와 주문서를 뺀 개발용 영어 텍스트를 지웠다.
- `Main.unity`의 Canvas에서 다음 오브젝트를 지웠다:
  - `HintText`: 조작법 안내, "[ESC] LEAVE"
  - `PromptText`: "[E] ...", "[SPACE] ..."
  - `MessageText`: 거절 사유와 알림
  - `TicketsText`: "ORDERS 2/4"
  - `OrdersPanel`/`OrdersText`: 주문 진행 디버그 목록
  - `PlatesText`
- 스테이션의 꺼져 있던 `Label`(TextMesh) 6개도 지웠다.
- `KitchenHud`는 골드(`MoneyText`)만 그리게 줄였다.
  - `Game.Notify`/`GameManager.Message`는 남겨 두었다. 지금은 받는 화면이 없지만 나중에 한글 알림 UI를 붙일 수 있다.
- `RemotePlayerView`: 상대 머리 위 활동 글자("GRILLING" 등)를 지웠다. 활동 상태 동기화는 그대로다. `NetworkE2E`의 해당 로그는 활동 값만 찍게 고쳤다.
- 미니게임 프리팹에서 다음을 지웠다:
  - `PrepChopMiniGame`의 "SPACE! SPACE! SPACE!"(`PrepChopView.hintText`는 비움)
  - `StackMiniGame`의 "DRAG INGREDIENTS ..."
- 남긴 것: 골드, 주문서(`OrderTicketView`, `SideOrderPanel`, `ReceiptView`), 설거지 남은 접시 수(숫자).

### 확인한 것
- 컴파일 오류 0. 콘솔의 오류 1건은 Package Manager 목록 가져오기 실패로, 이 작업과 관계없다.
- 씬에 남은 Text가 `MoneyText` 하나인 것과 `KitchenHud` 연결을 확인했다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다.
- 알림이 없어져서 장소를 못 쓰는 이유(예: 야채가 필요함)가 화면에 나오지 않는다. 초록 테두리와 아이콘 강조만 남았다.

## 2026-11-08 패티 굽기: 패티를 더 고기처럼

### 구현
- 회색 패티 한 장에 색을 곱하던 방식을 바꿨다. 상태별 그림 3장을 겹쳐 투명도로 섞는다. 모두 28x28이고 화면에서는 224px이다.
  - `Patty/patty.png`: 생고기. 붉은 다짐육 결에 하얀 지방 마블링이 있다.
  - `Patty/patty_cooked.png`: 익음. 갈색에 겉면 크러스트, 대각선 그릴 자국 두 줄, 육즙 반짝임이 있다.
  - `Patty/patty_burnt.png`: 탐. 숯처럼 검고, 갈라진 금과 재, 남은 불씨가 있다.
  - 세 장은 같은 울퉁불퉁한 외곽선이라 겹쳐도 어긋나지 않는다.
- `PattyGrillView`:
  - 새 구조체 `PattyLook`(Cook 0~1, Char 0~1)을 추가했다.
  - 기존 `PattyColor`를 `LookOf`로, `PlayOutcome`/`PlayFlip`의 인자를 `Color`에서 `PattyLook`으로 바꿨다.
  - `cookedLayer`/`burntLayer`의 알파로 익는 모습을 보인다. 레이어가 비어 있으면 예전처럼 색을 입힌다.
  - `burntBlend`는 0.85로 바꿨다(탄 모습이 잘 보이게).
- `PattyMiniGame`의 호출부 두 곳을 `LookOf`로 바꿨다.
- `PattyMiniGame.prefab`: `Patty`에 생고기 그림을 넣고, 자식 `Cooked`, `Burnt`를 추가해 연결했다.
- 그림 스크립트는 scratchpad의 `patty3.py`다. `art2.py`는 이제 패티를 그리지 않는다.

### 확인한 것
- 컴파일 오류와 경고 0. 생고기, 반쯤 익음, 익음, 반쯤 탐, 탐 미리보기를 확인했다.

### 확인하지 못한 것
- 실제 굽기 화면은 사용자가 테스트한다.

## 2026-11-08 주방 벽 통과 수정

### 원인
- `Main.unity`의 `Tilemap_Collision`에 타일 86칸(설정은 `ColliderType.Grid`)이 있었는데, 저장된 합친 충돌체(`CompositeCollider2D`)는 경로가 0개였다. 그래서 플레이어가 벽과 작업대를 그냥 통과했다.
- `KitchenTilemapBuilder`가 충돌 컴포넌트를 먼저 붙이고 타일을 나중에 깐 뒤, 합친 모양을 다시 만들지 않고 씬을 저장했다.

### 수정
- `KitchenTilemapBuilder.BuildTilemaps` 끝에 `BakeCollision`을 추가했다. `TilemapCollider2D.ProcessTilemapChanges()`와 `CompositeCollider2D.GenerateGeometry()`를 부른다.
- 현재 `Main.unity`에서 충돌 모양을 다시 만들어 저장했다.
  - 경로는 2개다. 바깥 벽 테두리, 그리고 안쪽 바닥 구멍(가운데 패스 열 포함)이다.
  - 씬 파일에 `m_CompositePaths`가 기록된 것을 확인했다.

### 확인한 것
- 컴파일 오류 0. 경로 좌표가 타일 배치와 일치한다.

### 확인하지 못한 것
- 실제 이동 충돌은 사용자가 플레이로 테스트한다.

## 2026-11-08 서버 구조 정리 문서(PDF)

### 작업
- `Docs/서버_네트워크_구조.pdf`를 추가했다. 코드 변경은 없다.
  - 계층 구조, 11바이트 패킷 헤더, 전송 방식별 처리(신뢰성 순서 보장, 비신뢰성 최신 상태, 제어 패킷, 전체 스냅샷, 요청/응답)와 락스텝을 쓰지 않은 이유
  - 접속, 판 시작, 상호작용, 미니게임 흐름
  - 동시 접근 규칙, 현재 예외 처리, 앞으로 처리할 것(우선순위 포함)
- 원본 HTML은 scratchpad의 `net_doc.html`이고, Edge 헤드리스로 PDF로 변환했다.

### 문서를 쓰며 찾은 문제 (수정하지 않음)
- 호스트가 클라이언트 요청을 처리하다 예외가 나면 `HandleMessage`가 잡기만 하고 응답을 보내지 않는다. 클라이언트는 `HasPendingRequest`가 계속 true라 상호작용을 더 할 수 없다. -> 해결됨 (2026-12-04 클라이언트 상호작용 잠김 수정)
- 손에 든 물건은 클라이언트가 요청에 실어 보내고 호스트가 그대로 믿는다. 설거지 결과 수도 64까지만 막고 실제로 들고 온 수와 비교하지 않는다.
- 재접속을 넣으려면 떠난 플레이어의 세션(주문 선점)과 손에 든 물건(특히 접시)을 정리하는 처리가 필요하다.

## 2026-11-20 3분 제한시간과 영업 종료 결과창

### 구현
- 판마다 제한 시간이 생겼다. `KitchenSettings.matchDurationSeconds` 기본값은 180초다.
  - 화면 위 가운데의 `TimerText`에 `M:SS`로 남은 시간이 나온다. 10초 이하면 빨간색이다(`KitchenHud`).
  - 시간은 양쪽에서 같이 줄지만, 판을 끝내는 것은 호스트(혼자 하기 포함)만 한다. 클라이언트는 호스트가 보낸 결과로 끝난다.
- 판이 끝나면:
  - `KitchenState.Close()`가 불린다. 이후 새 주문, 서빙, 상호작용(`KitchenRules.Interact`/`UseSpot`/`Complete`)을 거절한다. 늦게 도착한 요청이 결과를 바꾸지 못한다.
  - 하던 미니게임은 결과 없이 닫힌다(`MiniGameSession.ForceEnd`).
  - `PlayerAvatar.MovementLocked`가 판이 끝나면 항상 true다. 계산서나 미니게임이 잠금을 풀어도 움직이지 못한다.
- 결과창 `MatchResultScreen`(Canvas 맨 끝 오브젝트, 화면은 코드로 만든다):
  - "영업 종료!" 글자가 튀어나왔다가 사라진다.
  - 위쪽 요약판: 총 번 금액, 만든 버거 수, 버거 등급별 개수(S~D), 가게 등급.
  - 아래쪽: 서빙한 버거를 순서대로 카드 1열로 깐다(`ResultCardView`). 카드는 화면 아래에서 차례로 날아온다. 많으면 화면 안에 들어오게 겹친다.
  - 카드에 마우스를 올리면 1.15배로 커지고 40px 떠오르며 맨 앞에 그려진다.
  - 카드 내용: 버거 이름, 등급 글자(등급색), 별 9개 중 받은 수, 받은 금액.
  - "메인 화면으로" 버튼: 연결을 닫고 `MainMenu`로 간다.
- 가게 등급(`MatchGradeRules`)의 골드 기준: S 300, A 220, B 150, C 80, 그 아래는 D.
  - 버거 한 개는 10~37골드(10 + 별x3)다. 2인 협동 3분에 8~12개를 만든다고 보고 정한 임시 값이다.
  - `KitchenSettings`의 `minGoldForS/A/B/C`로 바꾼다.
- 서빙 기록: `KitchenState.ServedLog`에 쌓인다. `ServeResult`에 `MenuIndex`를 추가했다.
- 네트워크:
  - `MatchEnd` 메시지를 추가했다. 돈과, 버거마다 메뉴 번호, 별, 등급, 가격을 담는다(6바이트씩, 최대 180개).
  - `NetPeer.ProtocolVersion`을 11로 올렸다. 설정 해시에 제한 시간을 넣었다.
  - 판이 끝난 뒤(`NetworkSession.MatchFinished`) 상대가 나가도 메뉴로 끌려가지 않고 결과창에 남는다.

### 새 파일
- `Core/MatchResult.cs`, `Kitchen/MatchGradeRules.cs`, `Kitchen/ResultCardView.cs`, `Kitchen/MatchResultScreen.cs`

### 확인한 것
- 컴파일 오류와 경고 0.
- `Main.unity`에 `TimerText`와 `MatchResultScreen`이 추가되었고 `KitchenHud.timerText`가 연결되었다. 씬을 저장했다.

### 확인하지 못한 것
- 플레이는 사용자가 테스트한다. 빨리 확인하려면 `matchDurationSeconds`를 20 정도로 줄인다.
- 결과창 배치는 1920x1080 기준이다. 다른 비율에서는 확인하지 않았다.
- 서빙 직후 계산서가 떠 있을 때 판이 끝나면 계산서가 결과창 아래에서 마저 사라진다.

## 2026-11-20 골드 표시를 왼쪽 아래로

### 구현
- 골드를 왼쪽 위 `MONEY  123`에서 왼쪽 아래 골드판으로 옮겼다. 오른쪽 아래 접시 재고와 같은 높이(아래 24px, 높이 96px)라 좌우 대칭이다.
- `Main.unity` Canvas:
  - `MoneyPanel`(300x96): 반투명 진갈색 배경이다.
  - `CoinIcon`(72x72): 왼쪽에 있다.
  - 기존 `MoneyText`를 이 판 안으로 옮겼다. 56px 굵게, 금색, 검은 외곽선이다.
- 새 아이콘 `Assets/Art/Icons/icon_coin.png`:
  - 16x16 도트 금화다. 가져오기 설정은 `icon_plate.png`를 복사했다(Point, 16 PPU).
  - 그림 스크립트는 scratchpad의 `coin.py`다.
- `KitchenHud`:
  - 숫자만 천 단위 쉼표로 쓴다(`1,234`).
  - 돈이 늘면 글자가 1.25배로 커졌다가 0.25초에 걸쳐 돌아온다(`gainPulseScale`, `gainPulseSeconds`).

### 확인한 것
- 컴파일 오류와 경고 0.
- 1920x1080 기준으로 주문서 4장 줄의 왼쪽 끝은 351px이고 골드판 오른쪽 끝은 324px이다. 겹치지 않는다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다.
- 16:9보다 좁은 화면에서는 주문서 줄과 골드판이 가까워질 수 있다.

## 2026-11-20 타이머를 크고 눈에 띄게

### 구현
- `Main.unity`에 `TimerPanel`(280x120)을 추가했다. 위 가운데에 있고 배경은 골드판과 같은 반투명 진갈색이다.
- 기존 `TimerText`를 이 판 안으로 옮겼다:
  - 56px에서 92px 굵게로 키웠다.
  - 외곽선을 4px로 키웠다.
  - 가운데를 기준으로 커지도록 pivot을 가운데로 바꿨다.
- `KitchenHud`:
  - 경고 구간(10초 이하)에서는 빨간색이 되고, 초가 바뀔 때마다 1.3배로 커졌다가 0.3초에 걸쳐 돌아온다(`warnPulseScale`, `warnPulseSeconds`). 0:00에서는 멈춘다.
  - 골드와 시간이 같은 강조 함수 `Pulse`를 쓰게 정리했다.

### 확인한 것
- 컴파일 오류와 경고 0. `timerText` 연결이 유지되는 것을 확인했다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 테스트한다.

## 2026-11-20 골드판/시간판을 크림색 카운터 판으로

### 구현
- 새 그림 `Assets/Art/UI/ui_panel_counter.png`(16x16 도트, 9-slice):
  - 진갈색 테두리와 둥근 모서리가 있다.
  - 위쪽에 복숭아색 나무 띠가 있고, 가운데는 크림색 카운터, 아래는 반투명 그림자 2줄이다. 주방 카운터 타일과 같은 색 계열이다.
  - 가져오기: Point 필터, 압축 없음, PPU 100, border(좌2, 아래4, 우2, 위4).
  - 그림 스크립트는 scratchpad의 `panel.py`다.
- `Main.unity`:
  - `MoneyPanel`과 `TimerPanel`의 Image를 이 그림의 Sliced로 바꿨다. `pixelsPerUnitMultiplier` 0.25라서 도트 한 칸이 화면 4px이다.
  - 밝은 바탕에 맞게 글자를 진갈색(0.35, 0.2, 0.1)으로 바꾸고 검은 외곽선을 지웠다.
  - 아래 그림자만큼 글자와 동전을 4px 올렸다.
  - `KitchenHud`: `timerColor`를 진갈색으로, `warnColor`를 진한 빨강(0.85, 0.2, 0.15)으로 바꿨다.
- 코드 변경은 없다.

### 확인한 것
- 콘솔 오류와 경고 0. 스프라이트 border가 적용되었다.

### 확인하지 못한 것
- 실제 화면은 사용자가 테스트한다.

## 2026-11-20 결과창 플레이 테스트와 배치 수정 (사용자 요청)

### 테스트 방법
- 혼자 하기로 `Main.unity`를 플레이 모드로 실행했다. MCP로 `KitchenState` 명령(TryClaim/CompleteStep/TryPlaceOnTray/TryServe)을 실제 순서대로 불러 버거를 서빙했다.
- `Time.timeScale` 100으로 남은 시간을 빨리 흘려 판을 끝냈다. 결과창은 `ScreenCapture`로 찍어 확인했다(scratchpad의 `result1~4.png`).

### 결과
- 10개, 301G: 가게 등급 S, 등급별 S3 A3 B2 C1 D1. 계산이 맞다.
- 5개, 146G: 가게 등급 C. 계산이 맞다.
- 끝난 뒤 `TryAddOrder`는 거절된다. `Interact`도 "KITCHEN CLOSED"로 거절된다.
- 카드 호버가 동작한다(1.15배, 위로 이동, 맨 앞).
- "메인 화면으로" 버튼을 누르면 `MainMenu`로 이동했다.

### 테스트로 찾아 고친 것
- 카드 10장이 겹쳐 이름("양파 뺀 버ㄱ")과 별 줄이 잘렸다:
  - 카드를 220x300에서 170x270으로, 간격을 10으로, 양옆 여백을 60으로 줄였다. 이제 10장까지 겹치지 않는다.
  - 카드 안 글자 크기와 위치를 다시 맞췄다: 이름 22, 등급 100, 별 15.
- 요약판이 살짝 비쳐 뒤의 타이머가 보였다. 불투명하게 바꿨다.
- 배경 어둡게 하기가 약했다:
  - 원인: 프로젝트가 리니어 색 공간이라, 알파 0.88로 덮어도 크림색 타일이 화면 밝기 37% 정도로 보였다(픽셀 값으로 확인).
  - 알파를 0.96으로 올렸다.
- 씬에 저장된 `MatchResultScreen` 값(cardSize, cardGap, sideMargin)도 갱신했다.

### 확인하지 못한 것
- 알파 0.96으로 바꾼 뒤의 화면은 다시 찍지 않았다.
- 2인 협동에서 클라이언트 결과창은 확인하지 않았다.

## 2026-11-20 결과창 등급 도장 애니메이션

### 구현
- 가게 등급 "쾅":
  - 가게 등급은 카드가 다 깔리고 0.5초 뒤까지 숨겨 둔다.
  - 3배 크기, 투명, -25도에서 0.14초 동안 가속하며 떨어져 -8도로 박힌다. 이어서 0.9배로 눌렸다 돌아온다(0.12초).
  - 박히는 순간 같은 색 도장 테두리가 1.7배로 퍼지며 사라진다(잉크 퍼짐 0.35초).
  - 결과창 내용(`Content`)이 0.25초 동안 14px로 흔들린다. 어두운 배경은 흔들지 않는다.
  - 등급색 도장 테두리 안에 글자가 찍힌 모양으로 남는다.
- 카드 등급 "탁":
  - 카드가 나오고 0.2초 뒤, 등급 글자만 2배에서 0.12초에 떨어진다.
  - 카드마다 -6~6도 사이로 비스듬히 박힌다. 카드 번호로 정해서 매번 같다.
- 새 파일:
  - `Kitchen/StampEffect.cs`: Slam, Squash, InkBurst, Shake. `UiTween.Animate`로 시간을 진행한다.
  - `Art/UI/ui_stamp_ring.png`: 32x32 흰색 둥근 사각 링이다. 잉크가 빠진 점이 있고, 색은 등급색을 입힌다. 그림 스크립트는 scratchpad의 `ring.py`다.
- `MatchResultScreen`:
  - 요약판, 버튼, 카드를 `Content` 아래로 옮겼다(흔들기용).
  - 도장 값은 `[Header("도장 ...")]` SerializeField로 둔다.
  - 씬에서 `stampRingSprite`를 연결했다.
- `ResultCardView`: `StampGrade`를 추가했다. 등급 글자는 찍히기 전까지 꺼져 있다.

### 확인한 것
- 컴파일 오류와 경고 0.
- 플레이 모드에서 버거 10개(322G, S)를 서빙하고 결과창을 찍었다:
  - 찍히기 전에는 가게 등급이 비어 있다.
  - 찍힌 뒤 -8도, 1배로 박혔다.
  - 흔들림 뒤 `Content`는 (0,0)으로 돌아왔다.
- 처음 크기(300)는 "가게 등급" 글자를 가렸다. 240 크기, 글자 180, 조금 아래 위치로 고쳤다.

### 확인하지 못한 것
- 움직임의 속도와 손맛은 캡처로 볼 수 없다. 사용자가 확인한다. 값은 Inspector에서 조정할 수 있다.

## 2026-11-20 메인 화면 도트 꾸미기, 게임 이름 "Hambugi on & on" (사용자 요청)

### 구현
- 새 그림 `Assets/Art/UI/Menu/`:
  - `menu_logo.png`(195x58 도트): 왼쪽에 버거(아이콘 3배), 오른쪽에 "Hambugi"(번 색) 윗줄, "on & on"(치즈 색) 아랫줄이 있다. 진갈색 외곽선 2칸과 그림자가 있다.
  - `menu_bg_tile.png`(32x32): 진한 갈색 체크 바닥이다. 반복 타일로 쓴다.
  - 가져오기: Point 필터, 압축 없음, PPU 100, Full Rect 메시.
  - 그림 스크립트는 scratchpad의 `menu_art.py`(PNG 입출력은 `pngio.py`)다. 로고 글자는 스크립트 안의 비트맵 글자표로 그린다. 글자를 바꾸려면 `LINE1`, `LINE2`를 바꾸고(없는 글자는 표에 추가) 다시 실행한다.
- 새 스크립트 `Menu/MenuBob.cs`: 위아래로 둥둥 뜨는 효과. 도트가 번지지 않게 `pixelStep` 단위로 끊어 움직인다. 진폭, 주기, 위상은 Inspector 값이다.
- `MainMenu.unity`:
  - `MainMenu` 배경 Image를 바닥 타일 Tiled로 바꿨다(도트 1칸 = 4px).
  - 글자 제목 `Title`("BURGER CO-OP")을 지우고 `TitleLogo` Image를 (0, 290)에 975x290으로 두었다(도트 1칸 = 5px). `MenuBob`이 붙어 있다.
  - 버튼 3개를 `ui_panel_counter.png` Sliced로 바꿨다(도트 1칸 = 4px). 글자는 진갈색 48 굵게, 4px 위로 올렸다. 버튼 위치를 0, -140, -280으로 내렸다. 강조/눌림 색은 따뜻한 색으로 바꿨다.
  - `Decorations` 아래에 재료 아이콘 8개(버거, 번, 구운 패티, 채소, 동전, 고기, 다진 채소, 접시)를 양옆에 비스듬히 두었다(도트 1칸 = 6px). 각각 위상이 다른 `MenuBob`이 붙어 있고 클릭을 막지 않는다.
  - 연결 창과 설정 창은 바꾸지 않았다.
- `ProjectSettings`: `productName`을 "My project"에서 "Hambugi on & on"으로 바꿨다.
- `AGENTS.md`의 게임명을 바꿨다.
- 계획과 다른 점: 버튼용 새 그림을 만들지 않고 기존 `ui_panel_counter.png`를 그대로 썼다.

### 확인한 것
- 콘솔 오류와 경고 0.
- `MainMenuUI`의 버튼, 연결 창, 설정 창 연결이 그대로다.

### 확인하지 못한 것
- 실제 화면과 움직임은 사용자가 확인한다.
- `productName`이 바뀌어서 PlayerPrefs 저장 위치가 바뀐다. 기존 볼륨, 전체화면 설정은 처음값으로 돌아간다.

## 2026-11-20 신뢰성 메시지를 TCP로, 위치는 UDP 그대로 (사용자 요청)

### 구현
- 전송 나누기:
  - TCP: 접속 절차(Hello/Welcome/Reject), Bye, 하트비트(Ping/Pong), 신뢰성 메시지 전부(요청, 응답, 스냅샷, 미니게임 결과, 알림, 시작)
  - UDP: `PlayerState` 20Hz만. 늦게 온 옛 위치를 버리는 순번 비교는 그대로다.
  - 호스트는 TCP와 UDP를 같은 7777 포트로 연다.
- 새 파일 `Network/TcpStream.cs`:
  - TCP 연결 하나를 맡는다. 프레임은 `[길이 4][종류 1][내용]`이고 내용은 최대 64KB다.
  - 수신 스레드가 큐에 넣고 메인 스레드가 꺼낸다. `NoDelay`를 켰고 보내기 시간 제한은 1초다.
  - 지연 시뮬레이션이 있다. 유실 시뮬레이션은 UDP에만 있다.
- `NetPeer` 다시 작성. 공개 API와 `Host`/`Client` 시그니처는 그대로라서 `NetworkGame`, `ClientCommands`, `NetMessages`, `NetworkLobbyUI`는 바꾸지 않았다.
  - 호스트: `TcpListener`로 받는다. 첫 프레임 Hello로 버전과 해시를 확인하고, 방이 찼는지 본다. Welcome에 UDP 세션 토큰을 실어 보낸다.
  - 클라이언트: `ConnectAsync`로 메인 스레드를 막지 않고 접속한다. 5초 안에 Welcome이 없거나 접속이 거부되면 "NO RESPONSE FROM HOST".
  - UDP 짝 맞추기: 토큰이 맞는 패킷의 보낸 주소를 상대 UDP 주소로 삼는다(매번 갱신).
  - 하트비트: 1초 Ping/Pong으로 RTT를 재고(지수 평균) 수신 시각을 갱신한다. 5초 수신이 없거나 TCP가 닫히면 "CONNECTION LOST".
- `NetPacket.cs`: UDP 헤더를 8바이트(ProtocolId, 토큰, 순번)로 줄였다(`UdpHeader`).
- `ProtocolVersion` 11에서 12로 올렸다. `MaxReliablePayload`(64KB)를 새로 뒀다.
- `NetworkSession`: UDP와 TCP 중 하나라도 열지 못하면 열었던 UDP를 닫고 "PORT 7777 IS IN USE"를 돌려준다.
- 삭제: `ReliableChannel.cs`, `NetConnection.cs`, `ReliableChannelTests.cs`(사용자 결정).
- 테스트:
  - `KitchenRulesTests`의 스냅샷 크기 검사가 `NetPeer.MaxReliablePayload`를 본다.
  - `NetworkE2E`의 "말없이 사라짐" 두 곳: UDP를 닫고 갱신을 멈추는 것으로 흉내 낸다. 확인 뒤 `peer.Dispose()`로 TCP 포트를 돌려준다.
- 문서: `MULTIPLAYER_PLAN.md`(구조 그림, 파일 표, 프레임/헤더, 신뢰성과 끊김, 포트 포워딩 TCP+UDP), `AGENTS.md`.

### 확인한 것
- Unity 컴파일 오류와 경고 0. 게임 코드와 에디터 테스트 어셈블리 모두 컴파일된다.

### 확인하지 못한 것 (사용자가 테스트)
- `Tools/Network Test`의 E2E 전체. 특히 다음을 확인해야 한다:
  - 3번째 접속은 "ROOM IS FULL", 버전이 다른 접속은 "GAME VERSION DOES NOT MATCH"
  - 말없이 사라진 뒤 약 5초 만에 로비로 돌아오는지, UNSTABLE 안내가 뜨는지
  - 접속을 취소한 경우 "OTHER PLAYER LEFT"
  - `rtt=` 로그 값이 나오는지
- 실제 두 컴퓨터 사이 접속. Windows 방화벽은 TCP 허용 창이 새로 뜰 수 있다.

## 2026-11-20 TCP/UDP 분리 테스트 (사용자 요청)

### 단위 테스트 (EditMode, 24개)
- 23개 통과, 1개 실패.
- `LargestSnapshotFitsInOnePacket`(새 64KB 상한)은 통과했다.
- 실패한 `LastPlateGoesToFirstRequest`는 이번 작업과 관계없다. 커밋 `9787673`에서 `KitchenRules`의 문구를 "NO CLEAN PLATE ON THE STACK"으로 바꿨는데, 테스트는 아직 "NO CLEAN PLATE - WASH DISHES"를 기대한다. 고치지 않았다.

### 통합 테스트 (`Tools/Network Test`, 플레이 모드, 루프백)
| 테스트 | 결과 |
|---|---|
| Host With Fake Client (lossy, UDP 20% 유실, 100ms 지연) | 통과. 주문 처리 전 과정, 호스트와 복사본 상태 MATCH, 3번째 접속 ROOM IS FULL, 다른 버전 GAME VERSION DOES NOT MATCH, Bye 뒤 OTHER PLAYER LEFT |
| Host Detects Silent Client | 통과. 5.4초 만에 CONNECTION LOST, 몸 충돌 x=3.21(기대 3.20), 혼자 하기 재시작 |
| Host Survives Bad Messages | 통과. 쓰레기 UDP와 잘못된 메시지 뒤에도 연결 유지, NaN 위치 무시, UDP로 온 요청 무시, rtt=5.4ms, 접속 취소 1.1초 만에 OTHER PLAYER LEFT |
| Host Vanishes During Mini-Game | 통과. 잘못된 IP 4종 거절, UNSTABLE 안내 뒤 5.3초 만에 CONNECTION LOST, 다시 혼자 하기 정상 |
| Client With Fake Host (lossy) | 통과. 미니게임 결과 5건이 TCP로 호스트에 도착, 상태 MATCH, 위치 (5,-1) 전달, 호스트가 나가면 OTHER PLAYER LEFT |

- 콘솔 오류 0. 경고 1건은 Bad Messages 테스트가 일부러 보낸 잘린 메시지를 버린 기록이다(정상 동작).

### 확인하지 못한 것
- 실제 두 컴퓨터, Windows 방화벽, 공유기(NAT) 환경

## 2026-11-20 머리 위 상호작용 키 안내 (E / SPACE 키캡) (사용자 요청)

### 구현
- 새 그림:
  - `Assets/Art/UI/key_e.png`(16x16), `key_space.png`(29x16) 키보드 키캡 도트 그림이다.
  - 크림색 윗면, 진갈색 외곽선과 글자, 아래 2줄 옆면(입체감), 반투명 그림자가 있다. 카운터 판과 같은 색 계열이다.
  - 가져오기: Point 필터, 압축 없음, PPU 16.
  - 그림 스크립트는 scratchpad의 `key_art.py`다.
- 새 스크립트 `Kitchen/InteractKeyHint.cs`:
  - `PlayerInteractor`가 고른 대상을 읽어 머리 위에 키를 띄운다.
    - E: 가장 가까운 자리를 지금 쓸 수 있을 때(`SpotTarget.CanUse`). 자리 아이콘을 키우는 조건과 같다.
    - SPACE: 가장 가까운 장소를 쓸 수 있을 때(`Target != null && TargetAvailable`)
    - 둘 다면 E 왼쪽, SPACE 오른쪽으로 나란히 띄운다.
  - 빈손이면 높이 0.8이고, 물건을 들면 들고 있는 아이콘 위(0.8+0.45, 접시 장수만큼 더)로 올라간다.
  - 위아래로 까딱인다. 그림 1칸 단위로 끊어 움직인다.
  - `PlayerInteractor`가 꺼져 있으면(상대 캐릭터) 띄우지 않는다. 미니게임 중에는 대상이 없어 자연히 사라진다.
  - 크기, 높이, 간격, 까딱임 값은 Inspector에서 고친다.
- `Player.prefab`에 `InteractKeyHint`를 붙이고 두 그림을 연결했다. `PlayerInteractor`는 바꾸지 않았다.

### 확인한 것
- 컴파일 오류와 경고 0. 프리팹 연결 확인.

### 확인하지 못한 것
- 실제 화면은 사용자가 확인한다. 창고 앞 E, 미니게임 장소 앞 SPACE, 물건을 들었을 때 겹침, 키 크기를 본다.

## 2026-11-20 머리 위 키 안내 크게 (사용자 요청: 너무 작다)

- `InteractKeyHint` 값(프리팹과 스크립트 기본값 모두):
  - 키 높이(`size`)를 0.35에서 0.55로 키웠다(약 1.6배).
  - 머리를 가리지 않게 빈손 높이를 0.8에서 0.9로 올렸다.
  - 들고 있는 아이콘(위끝 0.95)과 겹치지 않게 들었을 때 추가 높이를 0.45에서 0.4로 바꿨다. 들었을 때 키 중심은 1.3이다.
  - 까딱임 폭을 0.04에서 0.05로 늘렸다.
- 화면 확인은 사용자가 한다. 더 키우거나 줄이려면 Player 프리팹의 `InteractKeyHint.size`를 고친다.

## 2026-11-20 머리 위 키 안내 더 크게 (사용자 요청)

- `InteractKeyHint` 값(프리팹과 스크립트 기본값 모두):
  - `size`를 0.55에서 0.8로 키웠다. 처음(0.35)의 약 2.3배다.
  - 빈손 높이를 0.9에서 1.05로 올렸다. 키 아래끝은 전과 같은 높이(약 0.65)다.
  - 들었을 때 추가 높이를 0.4에서 0.35로 바꿨다. 들었을 때 중심 1.4, 아래끝 1.0으로 들고 있는 아이콘(위끝 0.95)보다 위다.
  - 까딱임 폭을 0.06으로 늘렸다.
- 화면 확인은 사용자가 한다.

## 2026-11-20 머리 위 키 안내 조금 줄임 (사용자 요청)

- `InteractKeyHint`(프리팹과 스크립트 기본값):
  - `size`를 0.8에서 0.7로 줄였다.
  - 빈손 높이를 1.05에서 1.0으로 내렸다. 키 아래끝은 약 0.65로 그대로다.
  - 들었을 때 추가 높이는 0.35 그대로다. 중심 1.35, 아래끝 1.0으로 들고 있는 아이콘 위다.
  - 까딱임 폭을 0.05로 줄였다.

## 2026-11-20 머리 위 들고 있는 아이템 아이콘 크게 (사용자 요청)

- `HeldItemIcon`(프리팹과 스크립트 기본값):
  - `size`를 0.4에서 0.6으로 키웠다(1.5배).
  - 머리를 덜 가리게 `height`를 0.75에서 0.85로 올렸다. 아이콘은 0.55~1.15에 있다.
  - 접시를 겹쳐 들 때 장당 높이 `stackStep`을 0.07에서 0.1로 늘렸다(커진 크기에 맞춤).
- `InteractKeyHint`: 커진 아이콘과 겹치지 않게 맞췄다.
  - 들었을 때 추가 높이를 0.35에서 0.55로 올렸다. 키 중심은 1.55, 아래끝은 1.2다.
  - `heldStackStep`을 0.1로 바꿔 `HeldItemIcon`과 맞췄다.
- 상대 캐릭터도 같은 프리팹이라 함께 커진다. 화면 확인은 사용자가 한다.

## 2026-11-24 플레이어 캐릭터 그림(Boy/Girl), 걷기 애니메이션, 혼자 하기 캐릭터 선택 (사용자 요청)

### 구현
- 캐릭터 배정
  - 2인 협동: 왼쪽에서 시작하는 호스트가 Boy, 오른쪽에서 시작하는 클라이언트가 Girl이다(`NetworkGame.HostCharacter/ClientCharacter`).
  - 역할로 정해지므로 네트워크 메시지는 바꾸지 않았다(`ProtocolVersion` 유지).
  - 혼자 하기: 메인 화면의 싱글 플레이 버튼이 캐릭터 선택 창을 연다. BOY/GIRL 버튼을 누르면 `NetworkSession.StartSolo(character)`로 시작한다. Main 씬을 바로 실행하면 Boy다.
- 새 스크립트
  - `Kitchen/Data/CharacterLook.cs`: 캐릭터 그림 묶음 ScriptableObject(방향별 대기 1장 + 걷기 8프레임, 선택 창 초상화, 걷기 fps 10). `PlayerCharacter`, `FacingDirection` enum도 여기 있다.
  - `Kitchen/PlayerSpriteAnimator.cs`: 이동 방향(내 캐릭터는 Rigidbody2D 속도, 상대는 `RemotePlayerView.MoveDirection`)으로 4방향을 정하고, `Activity == Moving`이면 걷기 프레임을, 아니면 대기 그림을 보인다. Animator는 쓰지 않는다.
  - `Kitchen/Editor/PlayerArtSetup.cs`: `Tools/Kitchen/Setup Player Art` 메뉴. 그림 가져오기 설정, Look 에셋 생성, Player 프리팹 연결을 다시 맞춘다. 그림을 바꾸면 다시 실행한다.
  - `Menu/CharacterSelectPanel.cs`: 캐릭터 선택 창.
- 그림 가져오기: PPU 32(타일과 도트 크기 동일, 캐릭터 약 1.75칸), Point, 압축 없음. 걷기 시트는 64x64 격자 8칸, 피벗은 칸 아래 가운데로 통일했다(전에는 자동 분할이라 칸마다 중심이 달라 흔들렸다).
  - 파일 번호: 1 앞, 2 왼쪽, 3 오른쪽, 4 뒤. Boy는 `2-N`, Girl은 `1-N`. `-W`가 걷기, 번호만 있는 `2.png`/`1.png`의 첫 칸이 초상화다.
- 데이터: `Assets/Data/Kitchen/BoyLook.asset`, `GirlLook.asset`.
- `Player.prefab`: 임시 `Face` 삭제, `Body`는 흰색, 스케일 1, y -0.49(발끝을 충돌체 아래끝에 맞춤), `PlayerSpriteAnimator` 추가.
- 머리 위 표시를 캐릭터 머리(약 1.35) 위로 올렸다: `HeldItemIcon.height` 0.85 -> 1.75, `InteractKeyHint.height` 1.0 -> 1.9 (스크립트 기본값과 프리팹 모두).
- `RemotePlayerView`: 캐릭터가 그림으로 구분되므로 상대 캐릭터 하늘색 칠하기를 없앴다.
- `MainMenu.unity`: 환경설정 창을 복제해 `CharacterSelectPanel`을 만들었다(제목 CHOOSE YOUR CHEF, 닫기 X, 초상화가 들어간 BOY/GIRL 버튼). `MainMenuUI.characterSelect`에 연결했다.

### 확인한 것
- 컴파일 오류와 경고 0. Look 에셋의 방향별 그림(64x64, PPU 32, 걷기 8프레임), 프리팹 연결, Main 씬 Player 인스턴스에 몸통 관련 오버라이드가 없는 것을 확인했다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 확인한다: 선택 창 모양(버튼 글자 크기, 초상화 위치), 4방향 걷기/멈춤, 2인에서 상대 캐릭터 방향과 걷기, 머리 위 아이콘/키 높이, 큰 캐릭터가 장소 그림과 겹치는 모습.
- 정렬은 Y축 정렬을 쓰지 않아 캐릭터가 항상 장소 그림 위에 그려진다(정렬 순서 5, 기존과 같음).
- `ProjectSettings/Packages/com.unity.ai.assistant/Settings.json`은 Unity AI Assistant(MCP)가 바꾼 것으로 이 작업과 관계없다.

## 2026-11-24 미니게임 중 머리 위 활동 아이콘 (사용자 요청)

### 구현
- 미니게임 중인 플레이어 머리 위에 하는 일을 움직이는 아이콘으로 띄운다. 활동은 이미 위치와 함께 동기화되므로 상대 화면에서도 보인다. 네트워크 변경은 없다.
  - `Hambugi_Ic_Cook_Cook`(칼질): 빵 자르기(`PlayingBun`), 다지기(`Chopping`)
  - `Hambugi_Ic_Arcade_Play`(조이스틱): 굽기(`PlayingPatty`), 쌓기(`PlayingStack`), 설거지(`Washing`)
  - 서빙, 대기, 이동에는 띄우지 않는다.
- 새 스크립트
  - `Kitchen/Data/ActivityIconSet.cs`: 활동별 프레임 표(한 그림을 여러 활동이 함께 쓴다)와 fps(6).
  - `Kitchen/PlayerActivityIcon.cs`: `PlayerAvatar.ActivityChanged`로 켜고 끄며 프레임을 넘긴다. 크기 0.8(들고 있는 물건 아이콘 0.6보다 크게), 높이 1.85. 물건을 들고 있으면 0.6 + 접시 장수만큼 더 올린다. 정렬 순서 26.
- 그림 가져오기: 두 아이콘 모두 128x32 그림을 32x32 격자 4칸으로 다시 나눴다(전에는 자동 분할 6칸/4칸). Point, 압축 없음, PPU 32. `Tools/Kitchen/Setup Player Art` 메뉴에 포함했다.
- 데이터: `Assets/Data/Kitchen/ActivityIconSet.asset`. `Player.prefab`에 `PlayerActivityIcon`을 붙였다.

### 확인한 것
- 컴파일 오류와 경고 0. 활동별 프레임(4장, 32x32), 프리팹 연결을 확인했다. 아이콘 그림을 쓰는 다른 에셋은 없다.

### 확인하지 못한 것
- 플레이 화면은 사용자가 확인한다: 2인에서 상대 미니게임 중 아이콘이 뜨고 끝나면 사라지는지, 크기와 높이, 애니메이션 속도.

## 2026-11-24 다진 채소 아이콘 가시성 개선 (사용자 요청: 잘 안 보인다)

- `Assets/Art/Icons/icon_veggie_chopped.png`를 다시 그렸다. 16x16 크기와 가져오기 설정(PPU 16, Point)은 그대로다.
  - 전에는 초록/빨강 점이 흩어져 있어 바닥이나 장소 위에서 잘 보이지 않았다.
  - 지금은 진갈색 외곽선이 있는 나무 도마(오른쪽 손잡이, 아래 옆면 1줄) 위에 채소 조각을 한 더미로 모았다. 채소 색은 기존 그림의 색을 그대로 썼다.
  - 같은 파일이라 이 그림을 쓰는 모든 곳(머리 위 아이콘, 전달대, 장소 결과 칸, 쌓기대, 메인 화면)이 함께 바뀐다. 코드와 데이터는 바꾸지 않았다.
  - 그림 스크립트는 scratchpad의 `veggie_chopped_icon.ps1`이다(Pillow가 없어 System.Drawing으로 그렸다).
- 확인: Unity에서 다시 가져와 16x16, PPU 16, Point로 읽히는 것을 확인했다. 실제 화면은 사용자가 확인한다.

## 2026-11-24 가운데 전달대 타일 그림 교체 (사용자 요청)

- 가운데 기둥 전달대 4칸의 그림을 새 그림으로 바꿨다.
  - 재료 전달대 두 칸(p, i): `tile_passing_bun`, `tile_passing_ingredient` -> `tile_pass`
  - 접시 전달대 두 칸(n, d): `tile_plates_new`, `tile_plates_used` -> `tile_plates`
- 새 그림 가져오기 설정을 기존 타일과 맞췄다: PPU 32, Point, 압축 없음, 밉맵 끔, 32x48 한 장, 피벗 아래 왼쪽(위로 돌출되는 타일). 처음 들어왔을 때는 PPU 100, Bilinear, 압축이라 작고 흐리게 나올 상태였다.
- `KitchenTilemapBuilder.SpriteByCode` 매핑을 바꿔 `Build Tilemap`을 다시 돌려도 같은 그림이 나온다.
- Main 씬은 `Build Tilemap` 전체 재실행 대신(Grid와 장소/플레이어 위치를 다시 만들어 이후 손으로 고친 것이 사라질 수 있다) `Tilemap.SwapTile`로 그 4칸만 바꿨다. 충돌 칸은 그대로다.
- 새 타일 에셋: `Assets/Art/BackGround/Tiles/tile_pass.asset`, `tile_plates.asset`. 옛 타일 에셋과 그림은 지우지 않았다(이제 씬에서 쓰지 않음).
- 확인: Main 씬에 옛 전달대 타일 참조 0, 새 타일 참조 확인, 콘솔 오류 없음. 실제 화면은 사용자가 확인한다.

## 2026-11-30 2인 협동: 클라이언트가 나가도 판 유지, 재접속 (사용자 요청)

### 동작
- 판 도중 클라이언트가 나가면(창 닫기의 `Bye`, 소켓 끊김, 5초 시간 초과) 호스트는 시작 화면으로 가지 않고 판을 이어 간다. 이동, 상호작용, 주문 생성 모두 그대로다.
- 호스트가 나가면 예전처럼 판이 끝나고 클라이언트는 시작 화면으로 간다.
- 나간 클라이언트는 시작 화면의 2 PLAYERS에서 같은 IP로 JOIN하면 다시 들어간다. 마지막 주소가 미리 채워지고 `JOIN AGAIN TO REJOIN` 안내가 붙는다.
- 재접속 배치:
  - 빈손/물건을 든 채 서 있었음: 마지막 위치에 같은 물건(자취 포함)을 들고 나온다.
  - 미니게임 중이었음: 진행도는 버리고 미니게임 직전에 들던 물건을 들고 그 발판 앞(미니게임 중에는 이동이 잠겨 있어 마지막 위치가 곧 발판 앞)에 나온다. 나가는 순간 호스트가 주문 선점, 쌓기 접시와 쌓기대, 설거지통과 도마 점유를 풀어 호스트가 이어서 할 수 있다.
  - 그 자리가 호스트 캐릭터나 벽과 겹치면 가장 가까운 빈자리로 옮긴다.
- 호스트 화면 안내: `PLAYER 2 LEFT - WAITING TO REJOIN`, `PLAYER 2 REJOINED`. 클라이언트에는 `REJOINED THE KITCHEN`.
- 판이 시작되기 전(씬 로딩 중)에 나가면 예전처럼 호스트도 시작 화면으로 돌아간다. 결과창을 보는 중의 접속은 `MATCH ALREADY ENDED`로 거절한다.

### 구현
- `NetPeer`: 호스트는 상대가 끊기면 `Close` 대신 그 연결만 내려놓고(`DropRemote`) `RemoteLeft`를 낸 뒤 다음 접속을 받는다. 새 접속은 새 토큰을 받는다. `AcceptingClients`, `RejectReason.MatchOver` 추가. `ProtocolVersion` 12 -> 13.
- `NetworkSession`: `MatchInProgress`(판 시작 후 호스트가 남을지), `RemoteLeft` 이벤트, `LastHostAddress`. 게임 씬에서 재접속을 받으면 씬을 다시 불러오지 않는다. `MatchFinished`가 켜지면 새 접속을 막는다.
- `NetMessages`: `ClientHeld`(C->S, 손의 물건과 자취) 추가. `MatchStart`에 남은 시간, 내 자리, 호스트 자리, 물건, 자취, 재접속 여부를 싣는다(`MatchStartMessage`).
- `Core/PlayerSlotRecord.cs`(새 파일, Unity 비의존): 호스트가 기억하는 상대의 위치, 물건, 미니게임 세션과 그 직전 물건.
- `KitchenRules.AbandonSessions(playerId)`: 그 플레이어의 세션을 진행도 없이 모두 닫는다.
- `Kitchen/SpawnPlacement.cs`(새 파일): `Physics2D.OverlapCircle`(트리거 제외)로 빈자리를 고리 모양으로 찾는다. 수치는 `KitchenSettings.rejoinClearance/rejoinSearchStep/rejoinSearchRings`.
- `RemotePlayerView`: `LastReceivedPosition`, `ResetTo`(새 프로그램은 시계 기준이 달라 샘플과 시계 차이를 버린다).
- `GameManager.StartMatch`: 클라이언트가 판 도중 들어올 때 남은 시간을 받는다.
- `NetworkGame`: 호스트의 이탈/재접속 처리, 클라이언트의 `ClientHeld` 보고와 시작 상태 적용. 상대가 없는 동안에는 아무것도 보내지 않는다(전체 스냅샷을 재접속 때 다시 보낸다).

### 확인
- 배치 모드 컴파일 오류 0. EditMode 테스트 30개 중 29개 통과. 새 테스트 6개(세션 해제 3, 기록 2, `MatchStart` 왕복 1)는 모두 통과했다.
  - 실패 1개 `LastPlateGoesToFirstRequest`는 이번 작업 전부터 있던 것이다. 테스트는 `NO CLEAN PLATE - WASH DISHES`를 기대하는데 규칙 문구는 `NO CLEAN PLATE ON THE STACK`이다.
- E2E(`Tools/Network Test`)를 새 동작에 맞게 고쳤다. 실행은 하지 않았다(플레이 모드 필요).
  - Host With Fake Client: Bye 뒤 호스트가 판에 남는지.
  - Host Detects Silent Client: 번 미니게임 중 말없이 사라짐 -> 호스트 안내, 번 선점 해제 -> 재접속 시 번을 든 채 빈자리, 남은 시간 확인.
  - Host Survives Bad Messages: 판 도중 나가면 남고, 로딩 중 나가면 메뉴로 가는지.

### 알려진 한계
- 게임 안에 나가기 버튼은 없다. 나가는 방법은 창 닫기나 연결 끊김뿐이다.
- 재접속하는 사람이 같은 사람인지는 확인하지 않는다.
- 설거지 도중에 나가면 닦던 접시도 전부 더러운 접시로 돌아간다(미니게임 직전 물건 기준).
- 연결이 말없이 끊긴 경우 호스트는 5초가 지나야 나간 것으로 본다. 그 전에 다시 접속하면 `ROOM IS FULL`이다.
- 빈자리 찾기는 충돌체만 본다. 벽 너머 맵 밖이 비어 있으면 그쪽을 고를 수 있다. 안쪽 고리부터 보므로 보통은 가까운 바닥이 먼저 잡힌다.

## 2026-12-02 주방 타일을 새 아트로 교체 (사용자 요청)

### 구현
- `Assets/Art/BackGround/`에 새로 들어온 `tile_xxx 1.png` 12장의 import 설정을 기존 타일과 맞췄다(.meta 수정, guid 유지). PPU 100 -> 32, Filter Bilinear -> Point, 압축 끔, 스프라이트 피벗 Center -> BottomLeft.
- `KitchenTilemapBuilder.SpriteByCode`: 배치(`Layout`)는 그대로 두고 sink1, sink2, grill, stack, sauce, pass, plates, tomato, beef, bun, lettuce, cheese를 " 1" 그림으로 바꿨다. cut, serve, plates_return, trashbin, 벽, 바닥은 새 그림이 없어 그대로 둔다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`를 새로 만들었다. `Tiles/`에 `tile_xxx 1.asset` 11개가 생겼다(beef는 배치에 없어 만들어지지 않는다).

### 확인
- 컴파일 오류와 빌더 오류, 경고 없음. 플레이 확인은 하지 않았다.

### 알려진 한계
- 이전 그림과 이전 Tile 에셋(`tile_grill.asset` 등)은 쓰이지 않지만 그대로 남아 있다.
- 같이 들어온 `tile_cut.png`, `tile_pass_2.png`, `tiles_ingredient.png`는 쓰임이 정해지지 않아 이번에 쓰지 않았다.

## 2026-12-02 물건 아이콘: 들 때는 사이드뷰, 놓인 자리는 탑다운 (사용자 요청)

### 구현
- `ItemIconSet`: 항목에 `heldSprite`(사이드뷰)를 추가하고 `HeldSpriteOf`를 만들었다. 기존 `sprite`는 놓인 모습(탑다운)으로 쓴다. `heldSprite`가 비어 있으면 `sprite`를 쓴다.
- `HeldItemIcon`은 `HeldSpriteOf`를 쓴다. 선반 쪽(`PassSlot`, `PlatePass`, `PlateReturn`, `StationOutput`, `StackTray`)은 그대로 `SpriteOf`를 쓴다.
- 새 에디터 도구 `Kitchen/Editor/ItemIconArtSetup.cs`(`Tools/Kitchen/Setup Item Icons`)를 만들었다. 하는 일:
  - `Art/Icons/Icon_HandlingFood2.png`를 32px 칸으로 나누고, 칸마다 그림 부분만 감싸게 잘라 이름을 붙인다(bun_top, bun_side 등). PPU 32, Point 필터, 압축 끔.
  - `ItemIconSet`에 연결한다.
  - `Main.unity`의 Storage_Bun, Storage_Meat 아이콘을 탑다운으로 바꾼다.
- 연결: Bun, Meat, CutBun, CookedPatty, Burger(접시에 담긴 그림), CleanPlate, DirtyPlate. 야채(Veggie, ChoppedVeggie)와 야채 창고는 예전 그림 그대로다.
- 야채, 도마, 쟁반 칸도 이름을 붙여 잘라 두었지만 아직 쓰지 않는다.

### 확인
- 컴파일 오류와 경고 없음. 도구를 실행한 뒤 물건별 놓인 모습과 들고 있는 모습, 창고 아이콘 이름이 맞는지 확인했다. 플레이 확인은 하지 않았다.

### 알려진 한계
- HUD의 접시 수 표시(`PlateStockView`)와 미니게임 그림은 예전 아이콘을 그대로 쓴다.
- 아이콘은 그림의 큰 변 기준으로 크기를 맞춘다. 납작한 사이드뷰(접시 등)는 높이가 낮아 보일 수 있다.

## 2026-12-02 치즈 재료대를 야채로 변경 (사용자 요청)

### 구현
- `KitchenTilemapBuilder.Layout`: 왼쪽 벽 7번째 줄의 치즈 칸(`e`)을 양상추 칸(`l`)으로 바꿨다. 이 칸은 Storage_Veggie_2 자리다. 이제 야채 창고 두 칸이 같은 그림을 쓴다. `Tools/Kitchen/Build Tilemap`을 다시 실행했다.
- 코드 `e`(tile_cheese 1)의 매핑은 남겨 두었지만 배치에서는 쓰지 않는다.

### 확인
- 컴파일 오류와 경고 없음. 다시 만든 맵에서 그 칸이 `tile_lettuce 1`인 것을 확인했다.

## 2026-12-02 접시와 버거 아이콘 1.5배 (사용자 요청)

### 구현
- `ItemIconSet`: 항목에 `scale`(크기 배율)과 `ScaleOf`를 추가했다. 0은 1로 본다. 이 필드가 생기기 전 항목은 0으로 저장되어 있기 때문이다.
- `ItemIconSet.asset`: Burger, CleanPlate, DirtyPlate는 1.5, 나머지는 1이다.
- `SpotIcon.Show`, `StackedIcon.Show`에 `sizeScale` 인자를 추가했다. 들고 있을 때(`HeldItemIcon`)와 놓인 자리(`PassSlot`, `PlatePass`, `PlateReturn`, `StationOutput`, `StackTray`) 모두 배율을 적용한다.

### 확인
- 컴파일 오류와 경고 없음. `ScaleOf` 값을 확인했다. 플레이 확인은 하지 않았다.

### 알려진 한계
- 쌓기대(`StackTray`)에서 커진 깨끗한 접시 아이콘이 옆 재료 아이콘과 겹칠 수 있다.
- 접시를 여러 장 쌓을 때 장 사이 간격(stackStep)은 그대로다.

## 2026-12-02 재료 창고: 아이콘 대신 노란 테두리 (사용자 요청)

### 구현
- 새 파일 `Kitchen/PulsingOutline.cs`: `DestinationOutline`에 있던 깜빡이는 사각 테두리 그리기를 일반 클래스로 옮겼다. `DestinationOutline`은 이 클래스를 쓰고, 직렬화 필드와 판단 로직은 그대로다.
- `ItemStorage`: 창고 위 물건 아이콘(`icon` 등)을 없앴다. `PlayerInteractor.SetSpotTarget`이 `SetHighlighted(true)`를 부르면 창고 타일에 노란 테두리를 깜빡인다. 그때는 내가 쓸 수 있는 창고이거나, 같은 물건을 꺼내는 다른 칸(야채 2칸)이다. 색과 크기는 Inspector 값(`outline*`, `pulseSpeed`, `minAlpha`)이다. 무엇을 집는지는 기존 HUD 문구(TAKE ...)가 알려 준다.
- `ItemIconArtSetup`: 창고 아이콘 연결 부분을 지웠다.
- `Main.unity`를 다시 저장해 창고의 예전 아이콘 값을 정리했다.

### 확인
- 컴파일 오류와 경고 없음. 창고 4곳에 테두리 값이 들어갔고, `DestinationOutline` 10개가 그대로인 것을 확인했다. 플레이 확인은 하지 않았다.

## 2026-12-02 물건 아이콘에 노란 외곽선 (사용자 요청)

### 구현
- 새 파일 `Kitchen/SpriteRim.cs`: 아이콘과 같은 그림을 단색으로 칠한 사본 8장을 사방으로 조금 밀어 본체 뒤(같은 층, z를 조금 뒤)에 그린다.
  - 아이콘 스프라이트가 그림 부분만 감싸게 잘려 있어, 셰이더 방식은 가장자리가 잘린다. 그래서 이 방식을 썼다.
  - 두께는 월드 단위로 맞춘다. 본체 크기로 나누므로 그림 크기, 커지는 효과, 물건별 배율과 상관없이 같은 두께다.
- 새 에셋 `Art/Materials/IconRim.mat`: 내장 `GUI/Text Shader`를 쓴다. 텍스처 알파에 색을 곱해 그림 모양대로 단색으로 칠한다.
- `ItemIconSet`: 외곽선 설정 `rimMaterial`, `rimColor`(노랑), `rimWidth`(0.03)와 `HasRim`을 추가했다.
- `SpotIcon`, `StackedIcon`: 생성자에 선택 인자 `icons`를 추가했다. 아래 자리들이 생성할 때 이 값을 넘긴다: `PassSlot`, `PlatePass`, `PlateReturn`, `StationOutput`, `StackTray`.
- `HeldItemIcon`: 층마다 외곽선을 둔다. 그림이 없어 대신 그리는 동그라미에는 두르지 않는다.

### 확인
- 컴파일 오류와 경고 없음. 머티리얼 셰이더와 `HasRim`을 확인했다. 플레이 확인은 하지 않았다.

### 알려진 한계
- 반투명 아이콘(쌓기대에 아직 없는 재료)은 외곽선 사본이 겹치는 곳이 더 진하게 보이고, 본체 너머로 외곽선이 비칠 수 있다.
- 미니게임 UI, HUD 접시 수 표시는 대상이 아니다.

## 2026-12-02 반투명 아이콘은 외곽선 없음 (사용자 요청)

### 구현
- `SpriteRim.Sync`: 본체 알파가 1(`OpaqueAlpha` 0.999 이상)일 때만 외곽선을 켠다. 외곽선 색은 본체 알파를 곱하지 않고 `rimColor` 그대로 쓴다.
- 쌓기대에 아직 없는 재료(반투명)에는 외곽선이 없다. 재료가 놓이면 `StackTray.Refresh`가 `Sync`를 불러 외곽선이 생긴다. 직전 작업의 "알려진 한계"(반투명 아이콘의 외곽선이 진하게 겹침)가 해소됐다.

### 확인
- 컴파일 오류와 경고 없음. 플레이 확인은 하지 않았다.

## 2026-12-02 HUD 접시 수 아이콘을 새 도트로 (사용자 요청)

### 구현
- `Main.unity`의 `PlateStock`(`PlateStockView`)에서 `plateSprite`를 예전 `icon_plate.png`에서 새 시트의 `plate_top`으로 바꿨다. 선반 위 깨끗한 접시와 같은 그림이다. 코드는 고치지 않았다.

### 확인
- 지정된 스프라이트 이름을 확인했고, 콘솔 오류는 없다. 화면 확인은 하지 않았다.
- HUD는 UI Image라 노란 외곽선이 붙지 않는다.

## 2026-12-02 접시 반환구 타일 교체 (사용자 요청)

### 구현
- `KitchenTilemapBuilder.SpriteByCode`의 `r`(접시 반환구)을 `tile_plates_return`에서 `tile_plates 1`로 바꿨다. 예전 타일은 그림에 접시가 있어 위에 뜨는 더러운 접시 아이콘과 겹쳐 보였다. 새 타일은 위가 빈 민트 체크로, 가운데 접시 전달대와 같은 그림이다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`를 갱신했다.

### 확인
- 컴파일 오류와 경고 없음. 반환구 칸(위에서 7번째 줄 오른쪽 끝)이 `tile_plates 1`인 것을 확인했다. 화면 확인은 하지 않았다.

## 2026-12-03 비호스트 미니게임 결과 재현 검증 (사용자 요청)

설계: `Docs/superpowers/specs/2026-12-03-minigame-replay-verification-design.md`. 정리는 `MULTIPLAYER_PLAN.md`의 "미니게임 결과 재현 검증".

### 구현
- 새 폴더 `MiniGames/Verification/` (Unity 비의존): `MiniGameLog`(번, 패티, 쌓기, 설거지, 손질 기록), `IMiniGameVerifier`(`VerifyContext`, `ReplayResult`, `VerifyResult`, `VerifyVerdict`), 검증기 5종, `MiniGameVerifierSet`(시간 창 `TimeWindow` 포함).
- `KitchenRules`: 세션에 시작 시각, 시드, 수량을 둔다. `EnableVerification(검증기 묶음, 시계)`, `CompleteVerified`, `LeaveVerified`, `CompletionReport`를 추가했다. 기존 `Complete`/`Leave`의 처리부는 `Apply`/`Release`로 나눠 같이 쓴다. 패티 세션을 열 때 시드를 정해 `InteractOutcome.Seed`로 보낸다.
- 미니게임: `IMiniGame.Log`를 추가하고 각 미니게임이 Logic에 들어간 입력만 기록한다. 시각은 Logic에 넣은 deltaTime 합이다(`BunGaugeLogic.Elapsed`, `StackAssemblyLogic.Elapsed` 추가, 손질은 따로 센다). `MiniGameResult.log`로 전달한다. 호스트가 읽을 `Settings`(쌓기는 `View`도) 접근자를 열었다. `PattyGrillLogic.StarsFor`를 빼내 검증기와 같은 식을 쓴다.
- `MiniGameStation`: 패티에 호스트 시드를 넘기고, 설거지 결과와 Esc 나가기에 기록을 실어 보낸다. `IKitchenCommands.SubmitLeave`에 선택 인자 `log`.
- 네트워크: `MiniGameDone`/`MiniGameLeave` 뒤에 기록(`MiniGameLogCodec`, 길이 상한 포함), `InteractResponse`에 시드. `ProtocolVersion` 13 -> 14. 기록이 깨지면 메시지는 받고 기록만 null로 읽어 거부한다(세션이 닫히도록). 호스트는 판정을 `[Verify]` 로그로 남기고, 교정과 거부는 양쪽 화면에 띄운다.
- `GameManager.BuildVerifiers`: 미니게임 프리팹 설정과 쌓기 슬롯 사용 제한으로 검증기를 만든다. 하나라도 못 읽으면 검증을 끄고 오류를 남긴다.
- `KitchenSettings`: `verifyBaseOverhead`(6), `verifyOverheadPerRound`(2.5), `verifyMaxFps`(300), `verifyMinChopInterval`(0.03), `verifyTimeTolerance`(0.002), `miniGameSettings`(5개 설정 에셋, 에셋에 연결함). 접속 해시에 미니게임 설정을 `JsonUtility.ToJson` 글자로 더한다.
- 시연용 변조 `ResultTamper`(`UNITY_EDITOR || DEVELOPMENT_BUILD`에서만 동작): 클라이언트에서 F9 또는 `NetworkGame.tamper`로 `InflateClaim`(교정), `FakeBunTime`(거부)을 고른다.
- 테스트: `MiniGameVerifierTests`(검증기별 정상/교정/거부, 프레임 단위 플레이와 호스트 재현 일치, 규칙 연결, 직렬화), `HonestLogs`(테스트용 기록). `NetworkE2E`의 가짜 클라이언트가 정상 기록을 보내도록 고쳤고 `Tools/Network Test/Host Catches Tampered Results`를 추가했다.

### 설계와 다른 점
- 기록 길이 상한은 `KitchenSettings`가 아니라 `MiniGameLogCodec`의 상수다. 메시지 형식의 일부라 `NetMessages.MaxMatchEndBurgers`처럼 두었다.
- 경계 오차는 처음부터 허용했다. 번, 패티는 누른 시각을 `verifyTimeTolerance`만큼 앞뒤로 돌려 본 결과에 주장이 들어 있으면 주장을 쓴다. 설거지는 접시 1장의 0.01%.
- 시간 창 여유는 1라운드 게임에도 라운드당 값이 한 번 더해진다(기본 8.5초).
- `FakeBunTime`은 번만 변조한다.

### 확인
- Unity가 만든 csproj와 같은 참조, 정의로 `dotnet build`: 게임과 에디터(테스트) 어셈블리 모두 오류 0개.
- `MiniGameVerifierTests`와 `KitchenRulesTests`를 Unity 밖에서 리플렉션으로 실행: 59개 통과, 1개 실패. 실패한 `KitchenRulesTests.LastPlateGoesToFirstRequest`는 HEAD에서도 기대 문구("NO CLEAN PLATE - WASH DISHES")와 실제 문구("NO CLEAN PLATE ON THE STACK")가 달라 이번 작업 전부터 실패하던 것이다.
- Unity 에디터에서의 컴파일, EditMode 테스트 실행, `Tools/Network Test` E2E, 실제 2인 플레이는 하지 않았다. 열린 에디터가 아직 다시 불러오지 않았다.

### 알려진 한계
- 시간 창 기본값(6초 + 2.5초/라운드)은 연출 길이로 어림한 값이다. 실제 플레이에서 `[Verify]` 로그의 overhead를 보고 보정해야 한다. 클라이언트가 크게 멈추면(프레임 시간 상한 0.33초를 넘는 정지) 정상 결과가 거부될 수 있다.
- 손질에서 한 프레임에 칼질이 두 번 들어오면(아주 낮은 FPS) 간격 0으로 거부된다.
- 설거지 결과가 거부되면 넣은 더러운 접시는 돌아오지 않는다. 쌓기 슬롯 사용 제한은 접속 해시에 없다. 봇처럼 실시간으로 기록을 만드는 공격, 들고 온 접시 수, 손 물건, 이동은 검증하지 않는다.

## 2026-12-03 야채 아이콘을 새 도트로 (사용자 요청)

### 구현
- 새로 들어온 한 칸짜리 그림 2장을 야채 아이콘으로 쓴다. `Icon_HandlingFood.png`(양상추와 토마토)는 `Veggie`, `Icon_HandlingFood_-_.png`(도마 위 다진 채소)는 `ChoppedVeggie`.
- `ItemIconArtSetup`: 시트 하나만 자르던 `SliceSheet`가 경로와 칸 이름을 인자로 받게 해, 같은 방식(32 PPU, Point, 그림 부분만 감싸게 자르기)으로 새 그림 2장도 자른다. 스프라이트 이름은 `veggie`, `veggie_chopped`.
- 새 그림은 시점이 하나뿐이라 놓인 모습과 들고 있는 모습에 같은 그림을 연결한다.
- 메인 화면(`MainMenu.unity`) 장식 아이콘은 다른 물건도 예전 그림을 쓰고 있어 그대로 두었다.

### 확인
- Unity 연결 도구(unity-mcp, Pipeline 패키지)를 쓸 수 없어 `Tools/Kitchen/Setup Item Icons` 메뉴를 실행하지 못했다. 에디터에서 메뉴를 한 번 실행해야 `ItemIconSet.asset`에 반영된다. 컴파일 확인과 플레이 확인은 하지 않았다.

## 2026-12-03 야채 새 아이콘 실제 적용 (사용자 요청)

### 구현
- unity-mcp로 `Tools/Kitchen/Setup Item Icons` 메뉴를 실행했다. `Icon_HandlingFood.png`, `Icon_HandlingFood_-_.png`가 32 PPU, Point로 잘려 `veggie`, `veggie_chopped` 스프라이트가 생겼다.
- `ItemIconSet.asset`의 `Veggie`는 `veggie`, `ChoppedVeggie`는 `veggie_chopped`로 놓인 모습과 들고 있는 모습 둘 다 연결된 것을 확인했다. 다른 물건 연결은 그대로다.

### 확인
- 콘솔 오류 없음. 플레이 화면 확인은 하지 않았다.

## 2026-12-03 16:9 레터박스 (사용자 요청)

### 구현
- 문제: 16:9가 아닌 모니터에서 화면이 잘렸다. 전체 화면 모드가 FullScreenWindow라 모니터 해상도를 그대로 쓰고, 카메라는 높이 기준이라 16:10, 4:3에서 좌우가 잘렸다.
- `LetterboxCamera`(카메라에 붙임): 기준 해상도(1920x1080) 비율로 `camera.rect`를 가운데에 맞춘다. 남는 곳은 런타임에 만든 Overlay 캔버스(sortingOrder 32767)의 검은 Image 2장이 덮는다. 해상도가 바뀌면 다시 계산한다.
- `LetterboxCanvas`(씬 캔버스에 붙임): `CanvasScaler`를 Expand로 바꾸고, 기준 해상도 크기의 `Letterbox` 컨테이너를 가운데 만들어 기존 자식을 그 아래로 옮긴다. HUD가 띠 위가 아니라 16:9 영역 가장자리에 붙는다. `DefaultExecutionOrder(-1000)`로 다른 UI보다 먼저 실행한다.
- `MainMenu.unity`, `Main.unity`의 Main Camera와 Canvas에 붙여 저장했다. 미니게임 단독 테스트 씬은 건드리지 않았다.

### 확인
- 컴파일 오류와 경고 없음. 두 씬에 컴포넌트가 붙은 것을 확인했다. 다른 해상도(16:10, 4:3, 21:9)에서의 플레이 확인은 하지 않았다.

## 2026-12-03 창 모드 크기 조절 (사용자 요청)

### 구현
- `PlayerSettings.resizableWindow`를 켰다(`ProjectSettings.asset` `resizableWindow: 1`). 창 모드에서 테두리를 드래그해 크기를 바꿀 수 있다. 비율이 달라져도 앞 작업의 레터박스가 16:9 영역을 유지한다.
- `SettingsPanel`: 전체 화면 토글을 `ApplyFullscreen`으로 분리했다. 창 모드로 바꾸면 모니터 높이의 `windowedScreenFraction`(기본 0.75) 크기 16:9 창으로 연다. 예전에는 모니터 크기 그대로 열려 테두리를 잡을 수 없었다. 전체 화면으로 바꾸면 모니터 해상도의 FullScreenWindow로 돌아간다.
- 최소 창 크기 제한과 창 비율 고정은 Unity API가 없어 하지 않았다.

### 확인
- 컴파일 오류와 경고 없음. 에디터에서는 창 크기 조절을 확인할 수 없어 빌드 실행 확인은 하지 않았다.


## 2026-12-03 주방 맵 한 줄 내리기 (사용자 요청)

### 구현
- 맨 윗줄 조리대가 화면 위 끝에 붙어 그 위의 아이콘이 잘려서, `KitchenTilemapBuilder.Layout` 맨 위에 흰 벽(`W`) 한 줄을 넣고 맵 전체를 한 줄 내렸다.
- 화면 높이(11.25칸)에 맞춰 11줄을 유지하려고, 16:9를 채우려 추가했던 바닥 줄 하나(`W........W........W`)를 뺐다. 맨 아랫벽 줄과 쓰레기통 줄은 그대로다.
- 옮겨진 줄의 `StationPositions` y를 모두 1씩 내렸다. `PlayerStart`, `GridOrigin`, `CameraSize`는 그대로다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`에 반영했다.

### 확인
- 컴파일 오류 없음, 빌더 실행 후 `Station_Prep` y가 3.875이고 줄별 Tilemap 11개가 생성된 것을 확인했다. 플레이 확인은 하지 않았다.

## 2026-12-03 고기 창고 타일 변경 (사용자 요청)

### 구현
- 고기 창고 칸(`Storage_Meat`, 왼쪽 벽 위에서 5번째 줄)이 `t`(`tile_tomato 1`)로 배치되어 토마토 그림이 나왔다. `KitchenTilemapBuilder.Layout`의 해당 칸을 `b`(`tile_beef 1`)로 바꿨다.
- `Tools/Kitchen/Build Tilemap`을 다시 실행해 `Main.unity`에 반영했다.

### 확인
- 컴파일 오류 없음, 해당 칸 Tilemap 타일이 `tile_beef 1`인 것을 확인했다. 플레이 확인은 하지 않았다.

## 2026-12-03 주방 배경 음악 (사용자 요청)

### 구현
- `Main.unity` 루트에 `BGM` 오브젝트를 추가했다. AudioSource에 `Assets/Art/Kitchen Time Attack.mp3`를 넣고 loop, playOnAwake, 2D(spatialBlend 0)로 설정했다. 타일맵 빌더가 World 자식을 다시 만들기 때문에 World 밖 루트에 두었다.
- 음량은 기존 `UserSettings.Volume`이 `AudioListener.volume`으로 전역 적용하므로 환경설정 슬라이더가 BGM에도 그대로 적용된다. 새 스크립트는 없다.
- 긴 음악이라 mp3 임포트 Load Type을 Streaming으로 바꿨다.

### 확인
- 컴파일 오류 없음, 씬 저장과 AudioListener 1개를 확인했다. 실제 재생은 확인하지 않았다.

## 2026-12-04 인게임 메시지 HUD (사용자 요청)

계획: `Docs/superpowers/plans/2026-12-04-message-hud-plan.md`. 결정: 비정상 접근은 양쪽에 띄움, 결과창 위에도 띄움, 미니게임 오류 시연용 변조 모드는 추가하지 않음.

### 구현
- 새 파일 `Core/AlertKind.cs`: 알림 종류 `PlayerDisconnected`, `MiniGameError`, `AbnormalAccess`.
- 새 파일 `Kitchen/AlertTexts.cs`: 종류별 한국어 문구.
- `GameManager`: `AlertRaised` 이벤트와 `Alert(kind)`. 기존 `Notify`/`Message`(구독자 없음, 영어 개발용 문구)와 분리했다.
- 새 파일 `Kitchen/MessageHud.cs`: 좌상단 검정 글자. 자체 Canvas(정렬 600, 결과창 500 위), 최대 3줄, 4초 유지 후 0.5초 동안 사라짐, 같은 종류가 다시 오면 시간만 다시 채움. 결과창의 어두운 배경에서도 읽히게 흰 외곽선(`useOutline`, 끌 수 있음). 플레이 중 컴포넌트 메뉴 `Test: Show All Alerts`로 모양 확인.
- `Main.unity`: HUD Canvas 맨 끝에 `MessageHud` 오브젝트 추가.
- 검증 분류: `VerifyFault`(None, Timing, BrokenLog, Tampered)를 `VerifyResult`/`ReplayResult`에 추가. `ReplayResult.Broken`은 `WRONG LOG`, `BROKEN LOG`에 쓴다. 시간 창 위반은 Timing, 기록 없음과 종류 불일치는 BrokenLog, 그 밖의 불가능한 값과 교정(Corrected)은 Tampered.
- `CompletionReport.Alert`: Timing, BrokenLog -> `MiniGameError`, Tampered -> `AbnormalAccess`.
- 네트워크: `NetMessageType.Alert = 13`(종류 byte 하나), `NetMessages.Alert`/`TryReadAlert`(모르는 값은 버림). `ProtocolVersion` 14 -> 15.
- `NetworkGame`: 비호스트가 나가면 호스트에 연결 끊김 알림. 검증 결과 알림을 호스트에 띄우고 비호스트에 보냄. 호스트가 형식이 깨진 패킷을 받으면 양쪽에 비정상 접근 알림. 비호스트는 받은 알림을 띄움.
- 테스트: `FaultSeparatesTimingBrokenLogAndTampering`, `AlertRoundTripsAndUnknownKindIsIgnored`, 규칙 테스트에 `report.Alert` 확인. `Tools/Network Test/Host Catches Tampered Results`에 양쪽 알림, 깨진 패킷, 나감 알림 로그를 추가했다.

### 확인
- Unity csproj와 같은 참조로 `dotnet build`: 게임과 에디터 어셈블리 오류 0개(경고 4개는 기존 `ItemIconSet`).
- `MiniGameVerifierTests`, `KitchenRulesTests`를 Unity 밖에서 리플렉션으로 실행: 61개 통과, 1개 실패. 실패는 전부터 있던 `LastPlateGoesToFirstRequest` 문구 불일치다.
- Unity 에디터 컴파일, 씬에서 HUD 모양, `Tools/Network Test` E2E, 2인 플레이는 확인하지 않았다. 새 스크립트의 .meta는 직접 만들었다(에디터가 아직 불러오지 않음).

### 알려진 한계
- `WRONG ROUND COUNT`, `WRONG CHOP COUNT`처럼 개수가 맞지 않는 기록은 형식 깨짐이 아니라 조작(Tampered)으로 분류된다.
- 비호스트는 호스트가 보낸 깨진 패킷을 의심하지 않는다(로그만 남김).
- 기존 영어 `Notify` 문구는 여전히 화면에 나오지 않는다.

## 2026-12-04 클라이언트 상호작용 잠김 수정 (사용자 요청)

2026-11-08 기록의 "호스트가 클라이언트 요청을 처리하다 예외가 나면 응답을 보내지 않는다" 문제를 고쳤다.

### 구현
- 호스트 `NetworkGame.DispatchOnHost`: `InteractRequest`, `ItemRequest`의 규칙 호출(`Interact`, `UseSpot`, `ReturnItem`)을 `RunRule`로 감쌌다. 예외가 나면 `Debug.LogException`으로 남기고 기존 `InteractOutcome.Reject`/`ItemOutcome.Reject`("REQUEST FAILED - TRY AGAIN")를 같은 requestId로 보낸다. 메시지 형식은 그대로라 `ProtocolVersion`은 올리지 않았다(15 유지).
- 클라이언트 `ClientCommands`: 응답 대기 시간 제한. `ExpirePending(deltaTime)`을 `NetworkGame.LateUpdate`에서 매 프레임 부르고, 제한 시간이 지나면 대기를 풀고 거절("NO RESPONSE FROM HOST")로 콜백한다.
  - 제한 시간은 `KitchenSettings.requestTimeoutSeconds`(기본 5초, 최소 1초, "요청 응답 (2인 협동)" 묶음). 에셋에도 값을 넣었다. 각자 로컬 값이라 접속 해시에는 넣지 않았다.
  - 늦게 온 응답: `pendingRequestId`를 그대로 두므로 다음 요청 전에는 콜백이 비어서, 다음 요청 뒤에는 번호가 달라서 기존 비교로 버려진다.
  - 포기한 상호작용이 늦게 수락되어 미니게임 세션이 열려 있으면, 클라이언트는 그 미니게임을 열지 않았으므로 바로 `SubmitLeave(세션, 0)`을 보내 주문 선점을 푼다(값 0이면 검증 없이 해제된다).
- 거절 처리 확인: `Station.Interact`와 `ItemSpots.Apply`는 거절이면 알림만 띄우고 손의 물건, 자취, 활동을 바꾸지 않는다. 호스트도 수락일 때만 `clientRecord`를 바꾸므로 거절 응답으로 양쪽 손 기록이 어긋나지 않는다.

### 확인
- Unity csproj로 `dotnet build`(에디터 어셈블리, 게임 어셈블리 포함): 오류 0개, 경고 4개는 기존 `ItemIconSet`.
- 플레이 테스트, Unity 에디터 컴파일, `Tools/Network Test` E2E는 하지 않았다(사용자가 직접 플레이 테스트).

### 알려진 한계
- 규칙이 상태를 일부 바꾼 뒤 예외가 나면 그 변경은 되돌리지 않는다. 바뀐 주방 상태는 스냅샷으로 클라이언트에 전해지지만, 예를 들어 전달대에서 꺼낸 직후 예외가 나면 그 물건은 사라진다.
- 제한 시간이 지난 뒤 늦게 수락된 물건 요청(놓기, 집기, 되돌리기)은 되돌리지 않는다. 호스트는 옮겼는데 클라이언트 손은 그대로라 물건이 사라지거나 겹칠 수 있다. 호스트가 이제 예외에도 응답하므로 5초 넘게 응답이 늦는 경우(연결이 거의 끊긴 상태)에만 생긴다.
- 형식이 깨진 요청 패킷(requestId를 읽기 전후의 `EndOfStreamException`)은 여전히 응답 없이 버리며, 이 경우는 클라이언트 시간 제한으로 풀린다.

## 2026-12-05 손에 든 물건 호스트 권한 (사용자 요청)

손에 든 물건의 원본을 각 클라이언트에서 호스트의 주방 상태로 옮겨, 서버와 클라이언트의 손이 스냅샷마다 같아지게 했다. 설계는 `Docs/superpowers/specs/2026-12-05-held-item-authority-design.md`, 구현 계획은 `Docs/superpowers/plans/2026-12-05-held-item-authority-plan.md`.

### 구현
- `KitchenState`: 플레이어별 손(`ItemStack`)과 자취(`ItemSpot[]`). `HeldOf`, `TrailOf`, `SetHeld`(빈손이면 자취도 비움, 바뀔 때만 `Changed`). 스냅샷에 `Hands`를 넣고, 없는 손은 빈손으로 복원한다.
- `KitchenRules`: 손을 바꾸는 공개 API는 `UseSpot(playerId, spot)`, `UseStorage(playerId, item)`, `ReturnItem(playerId)`뿐이다. 손의 물건과 자취는 요청이 아니라 상태에서 읽는다.
  - 장소 상호작용은 손의 물건을 확인한다(`HandReason`, 문구는 기존 클라이언트 프롬프트와 같음). 미니게임을 열 때 손에서 재료를 가져가고, 나가기, 시작 실패, 연결 끊김이면 돌려주며, 완료되면 소모한다. 결과가 거부되면 번, 고기, 야채는 돌려주지 않는다.
  - 설거지는 손의 더러운 접시 수(최대 `MaxPlatesPerWash`)를 가져가고, 닦지 못한 접시는 손에 돌려준다(결과가 거부되어도 돌려준다). `DishVerifier`는 기록의 접시 수가 들고 온 수와 다르면 거부한다.
  - 미니게임 세션 중에는 손 변경과 다른 상호작용을 막는다(`FINISH THE MINI-GAME FIRST`).
  - 창고는 씬의 창고 칸 목록(`SetStorageItems`, `GameManager.StartMatch`에서 채움)에 있는 물건만 꺼낼 수 있다.
- 클라이언트 쪽(`ItemStorage`, `IItemSpot`, `MiniGameStation`, `ServeStation`): `player.SetHeld`를 모두 지우고 요청만 보낸다. 거절일 때만 알림을 띄운다. 캐릭터의 손은 `NetworkGame.ApplyHands`가 `State.Changed`마다 상태에서 맞추는 표시용 사본이다(혼자 하기, 호스트, 클라이언트 모두).
- 네트워크: `ClientHeld` 메시지(12, 재사용하지 않음)와 `PlayerState`, `MatchStart`, `ItemResponse`의 손 필드를 지웠다. `ItemRequest`에 `Storage` 모드와 창고 물건을 넣었다. 스냅샷 끝에 손 개수와 손별 물건, 자취를 붙였다. `ProtocolVersion` 15 -> 16.
- `PlayerSlotRecord`는 재접속 위치만 기억한다. 손은 주방 상태에 남아 재접속 때 스냅샷으로 돌아간다.
- 테스트: `KitchenRulesTests`(손 스냅샷, 창고, 세션의 재료 소모와 반환, 설거지 접시 수, 세션 중 잠금, 서빙, 자취 없는 내려놓기, 요청 왕복, 연결 끊김 반환 등), `MiniGameVerifierTests`(접시 수 불일치, 거부된 설거지와 번), `NetworkE2E`(요청 전에 호스트 상태에서 손을 채우도록 수정).
- `MULTIPLAYER_PLAN.md`에 손 동기화 구조와 메시지 표 변경을 반영했다.

### 확인
- Unity csproj로 `dotnet build`: 게임과 에디터 어셈블리 오류 0개(경고 4개는 기존 `ItemIconSet`).
- `KitchenRulesTests`, `MiniGameVerifierTests`를 Unity 밖에서 리플렉션으로 실행: 76개 통과, 1개 실패. 실패는 전부터 있던 `LastPlateGoesToFirstRequest` 문구 불일치다.
- Unity 에디터 컴파일, 에디터 안 EditMode 테스트, `Tools/Network Test` E2E, 2인 플레이는 확인하지 않았다.

### 알려진 한계
- 보장 범위: 원본이 호스트 하나라, 클라이언트는 응답 직전에 오는 스냅샷을 받은 뒤 호스트와 같은 손을 가진다. 그 사이(왕복 지연 동안)는 이전 손이 보인다. 예측 표시는 하지 않는다.
- 창고에서 꺼내기도 이제 호스트를 거치므로 클라이언트는 왕복 지연만큼 늦게 손에 들어온다.
- 2026-12-04 기록의 "제한 시간 뒤 늦게 수락된 물건 요청으로 물건이 사라지거나 겹칠 수 있다" 문제는 손을 스냅샷에서 받으므로 해소되었다.
- 한 번에 닦는 접시 상한(64)을 넘는 접시는 손에 남는다.
- 이동 위치와 상호작용 거리는 여전히 검증하지 않는다.

## 2026-12-05 이동 위치와 상호작용 거리 검증 (사용자 요청)

호스트가 비호스트의 UDP 위치를 그대로 적용하고, 장소/자리 요청도 위치와 상관없이 처리하던 문제를 막았다. 구조는 `MULTIPLAYER_PLAN.md`의 "이동 위치와 상호작용 거리 검증"에 정리했다.

### 구현
- `Network/MovementVerifier.cs`(Unity 비의존): `MovementVerifier`(영역, 속도, 시계 판정. 통과한 마지막 위치를 기억), `ViolationCounter`(짧은 시간에 몰린 위반만 알림), `MovementLimits`, `MoveVerdict`.
  - 경과 시간은 상대가 보낸 시각으로 재고(몰림, 유실에 강함), 상대 시계가 호스트 시계보다 앞서는지 함께 본다. 시계 기준은 가장 늦게 온 패킷의 오프셋이고 초당 `moveClockRecovery`씩 내려와 지연이 튄 뒤 풀린다.
  - 속도 초과 여유는 패킷마다 주지 않고 최대 `moveSlack`까지 모아 두고 초당 `moveSlack`씩 채운다. 패킷마다 주면 20Hz에서 초당 6 단위가 더해져 2배 속도도 통과했다.
- `Kitchen/InteractionReach.cs`: 장소(`Station.All`)와 자리(`ItemSpots.All`)까지의 거리. `IItemSpot.Serves(spot, storageItem)`를 추가해 6개 자리 구현이 자기 요청인지 답한다.
- `NetworkGame`(호스트): 판 시작과 재접속에서 검증 기준을 놓은 자리로 잡는다. 위치 패킷은 통과할 때만 그리고, 미니게임 활동은 그 세션이 열려 있을 때만 믿는다. `InteractRequest`, `ItemRequest`(되돌리기 제외)는 거리 밖이면 `TOO FAR AWAY`로 거절한다. 위반은 `[Verify]` 경고, 몰리면 `AbnormalAccess` 알림.
- `KitchenSettings`: "이동 검증" 묶음(`moveAreaMin/Max`, `moveSpeedTolerance`, `moveSlack`, `moveClockTolerance`, `moveClockRecovery`, `interactRangeTolerance`, `moveViolationWindow`, `moveViolationLimit`), 에셋에도 값을 넣었다. `playerSpeed`, `interactRange`를 접속 해시에 넣었다(다른 빌드끼리는 접속 거절). 캐릭터 속도는 `BeginLocalPlay`에서 `playerSpeed`로 맞춘다(지금까지 쓰이지 않던 값, 프리팹 값과 같은 6.5).
- 메시지 형식은 바뀌지 않아 `ProtocolVersion`은 16 그대로다.
- 테스트: `MovementVerifierTests`(16개: 정상 걷기, 몰림, 유실, 순간이동, 계속 2배 속도, 거부 뒤 회복, 영역 밖, 시계 역행/점프/1.5배, 지연 튐 회복, 재설정, 위반 횟수). `NetworkE2E`의 가짜 상대가 `FakeWalker`로 장소까지 걸어간 뒤 요청하도록 고쳤고(Host, Timeout, Tamper), `Host Survives Bad Messages`에 순간이동/영역 밖 위치와 먼 요청 확인을 더했다.

### 확인
- Unity csproj로 `dotnet build`(새 파일을 csproj에 추가): 게임과 에디터 어셈블리 오류 0개(경고 4개는 기존 `ItemIconSet`).
- `MovementVerifierTests`, `KitchenRulesTests`, `MiniGameVerifierTests`를 Unity 밖에서 리플렉션으로 실행: 92개 통과, 1개 실패. 실패는 전부터 있던 `LastPlateGoesToFirstRequest` 문구 불일치다.
- Unity 에디터 컴파일, 에디터 안 EditMode 테스트, `Tools/Network Test` E2E, 2인 플레이는 확인하지 않았다. 새 스크립트의 .meta는 직접 만들었다.

### 알려진 한계
- 벽은 보지 않는다. 걷는 속도 안에서 벽이나 조리대를 통과하는 조작은 막지 못한다.
- 거부된 위치를 클라이언트에 바로잡아 주는 메시지는 없다. 조작한 클라이언트 화면과 호스트 화면의 위치가 달라지지만, 판정은 호스트가 통과시킨 위치로 한다.
- 1.1배보다 느린 시계 가속은 잡지 못한다(속도 여유 안).
- 영역 기본값은 카메라 화면(가로 20, 세로 11.25)이다. 주방 맵이 화면보다 커지면 `moveAreaMin/Max`를 맞춰야 한다.
- 호스트 자신의 위치는 검증하지 않는다(호스트가 신뢰 기준).

## 2026-12-05 development에 main 머지, 씬 충돌 해결 (사용자 요청)

### 구현
- `MainMenu.unity`: main 버전을 그대로 썼다. development 쪽 변경은 Unity가 자동으로 붙인 `UniversalAdditionalCameraData`뿐이었고, main의 `LetterboxCamera`와 fileID(699295551)가 같아 둘을 합치면 씬이 깨진다. URP 카메라 데이터는 Unity가 다시 붙인다.
- `Main.unity`: main 버전(타일맵 재배치, Letterbox, BGM)을 받고 development의 `MessageHud` 오브젝트(fileID 1712340001~3)를 다시 넣었다. Canvas(713678305) 자식 목록 끝에 연결했다.
- 이 작업 로그는 양쪽 기록을 날짜순으로 합쳤다.
### 확인
- 충돌 표시 없음, 두 씬 모두 fileID 중복 없음. Unity 컴파일과 플레이 확인은 하지 않았다.
