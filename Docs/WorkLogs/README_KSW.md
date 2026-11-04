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
