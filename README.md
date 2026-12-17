# BurgerCoop

버거 가게 주방에서 주문을 받고, 미니게임으로 버거를 만들어 서빙하는 Unity 게임입니다.
26년 9월 ~ 26년 12월 (26년 2학기)
## 게임 소개

손님 주문이 일정 간격으로 자동으로 쌓이면(최대 4개, 화면 하단에 표시) 주방의 각 스테이션에서 미니게임을 플레이해 버거를 완성합니다.
미니게임 결과는 별(★)로 환산되며, 별 합계에 따라 버거 등급(S/A/B/C/D)과 판매 가격이 결정됩니다.

### 진행 순서

1. **주문** — 시작하자마자 1개, 이후 5초마다 자동으로 생깁니다. 4개가 차면 멈추고, 하나를 서빙하면 5초 뒤 다시 생깁니다.
2. **번 굽기** — 게이지 타이밍 미니게임
3. **패티 굽기** — 그릴 미니게임
4. **재료 쌓기** — 레시피대로 재료를 드래그해 쌓기 (깨끗한 접시 필요)
5. **서빙** — 완성된 버거를 제공하고 보상 획득
6. **설거지** — 더러워진 접시를 닦아 다시 사용

### 등급 / 가격

- 번 + 패티 + 쌓기 별 합계(0~9)로 등급 결정
- 가격 = 기본 가격 + 별당 가격 × 별 합계
- 기준값은 `KitchenSettings`에서 조정

## 개발 환경

- Unity **6000.3.24f1**
- Universal Render Pipeline (URP)
- Input System

## 시작하기

1. [Unity Hub](https://unity.com/download)에서 위 버전의 에디터를 설치합니다.
2. 저장소를 클론합니다.
   ```bash
   git clone <repository-url>
   ```
3. Unity Hub에서 **Add → Add project from disk**로 폴더를 추가해 엽니다.
4. `Assets/Scenes/Main.unity`를 열고 Play 합니다.

## 프로젝트 구조

```
Assets/
├─ Art/            아트 리소스
├─ Data/           ScriptableObject 설정 데이터
├─ Prefab/         프리팹
├─ Scenes/
│  ├─ Main              메인 주방
│  ├─ MiniGame_Bun      번 미니게임 (단독 테스트용)
│  ├─ MiniGame_Patty    패티 미니게임
│  ├─ MiniGame_Stack    쌓기 미니게임
│  ├─ MiniGame_Dish     설거지 미니게임
│  └─ ResultScene       결과 화면
└─ Scripts/
   ├─ Core/       게임 총괄 (GameManager 싱글톤, KitchenState)
   ├─ Kitchen/    주방 로직 (주문, 스테이션, 플레이어, HUD, 가격/등급)
   └─ MiniGames/  미니게임 (Bun, Patty, Stack, Dish, 공통 모듈)
```

## 코드 구성

- `Core/GameManager` — 한 판을 총괄하는 싱글톤 (`GameManager.Instance`). KitchenState 생성, 주문 자동 생성, 연출 이벤트
- `Core/KitchenState` — 주방의 모든 게임 상태와 규칙 (Unity 비의존, 상태 변경은 명령 메서드로만)
- `Kitchen/Station` — 상호작용 가능한 스테이션의 기반 클래스 (`MiniGameStation`, `ServeStation`)
- `MiniGames/IMiniGame`, `MiniGameHost` — 미니게임 공통 인터페이스와 실행 호스트
- 각 미니게임은 `Logic`(순수 로직) / `View`(표시) / `Settings`(밸런스 값)로 분리

## 라이선스

TBD
