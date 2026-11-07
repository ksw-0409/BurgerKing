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
