# 손에 든 물건 호스트 권한 설계

> 2026-12-05. 사용자 요청: "손에 든 물건도 동기화를 보장하려고 해. 수정 범위는 이 문제로 한정하고, 관련 없는 리팩터링은 하지마"

## 의도

손에 든 물건(물건, 개수, 자취)을 주방 상태처럼 호스트가 판정하고, 두 화면이 같은 값을 보이게 한다.
지금은 클라이언트가 창고, 미니게임 시작과 나가기, 서빙, Esc 내려놓기에서 손을 직접 바꾸고,
공용 자리 요청에서도 호스트가 클라이언트가 보낸 `held`를 믿는다. 그래서 물건을 만들어 낼 수 있고,
상대 손 표시는 UDP로 온 값이라 어긋날 수 있다.

## 목표

- 두 플레이어의 손은 호스트의 `KitchenState`에만 원본이 있다. 손을 바꾸는 모든 경로는 `KitchenRules`를 거친다.
- 클라이언트는 내 손과 상대 손 모두 스냅샷으로만 받는다. 요청에 손의 물건을 싣지 않는다.
- 호스트와 혼자 하기도 같은 규칙(`HostCommands`)을 탄다.
- 재접속 때 손은 스냅샷으로 복구된다.

## 하지 않는 것

- 위치, 이동, 상호작용 거리 검증
- 설거지통, 도마, 조리대 점유를 스냅샷에 넣는 일
- 미리 반영(예측)과 되감기. 클라이언트 손은 응답 직전 스냅샷이 올 때 바뀐다
- 관련 없는 리팩터링. 프롬프트 문구용 클라이언트 쪽 손 조건(`PlayerReason`, `CanUse`, `PromptFor`)은 그대로 둔다

## 실패로 보는 것

- 물건이 사라지거나 두 개가 되는 경로가 생김(특히 미니게임 시작 실패, Esc 나가기, 연결 끊김)
- 혼자 하기나 호스트 자신의 조작이 느려지거나 동작이 달라짐
- 응답이 왔는데 손이 아직 옛 값인 순간이 보임

## 접근 방식

| 방식 | 내용 | 판단 |
|---|---|---|
| **A. 손을 호스트 주방 상태에 둔다** | 손을 `KitchenState`에 두고 모든 변경을 `KitchenRules`로. 스냅샷으로 전달 | **선택.** 판정 원본이 하나라 보장이 정확하고 기존 "판정 후 전체 스냅샷" 구조를 그대로 따른다. 창고도 왕복 지연만큼 늦어진다 |
| B. 클라이언트가 바꾸고 호스트가 검사 | 지금처럼 바꾸고 `ClientHeld`로 알리면 호스트가 따라 계산해 어긋나면 교정 | 규칙이 두 곳에 생기고 어긋날 때 물건이 튄다 |
| C. A + 창고만 미리 반영 | 창고 결과를 먼저 보여 주고 다르면 되돌림 | 줄어드는 지연에 비해 복잡도가 크다 |

## 설계

### 상태: `KitchenState`

- 플레이어별 손 `ItemStack` 과 자취 `ItemSpot[]`. 플레이어 번호는 호스트 0, 클라이언트 1(`HostCommands.HostPlayerId`, `NetworkGame.ClientPlayerId`와 같다). 칸 수는 2로 고정 상수.
- 읽기 `HeldOf(playerId)`, `TrailOf(playerId)`. 바꾸기 `SetHeld(playerId, stack, trail)`은 `Changed`를 낸다. 빈손이면 자취도 비운다(`PlayerAvatar.SetHeld`와 같은 규칙).
- `KitchenSnapshot`에 `Hands` 배열(물건, 개수, 자취)을 더하고 `CreateSnapshot`/`ApplySnapshot`이 주고받는다.

### 규칙: `KitchenRules` (playerId를 받도록 바꾼다)

- 공용 자리: `UseSpot(playerId, spot)`, `ReturnItem(playerId)`. 손과 자취는 상태에서 읽고, 수락되면 상태의 손을 바꾼다. 판정 내용(`ApplySpot`, `TryPutBack`, `spotTrails`)은 그대로 쓴다.
- 창고: 새 `UseStorage(playerId, item)`. 빈손이면 `(item, 1)`과 자취 `[Storage]`, 같은 물건을 들고 있으면 빈손, 그 밖은 `HANDS FULL`. 창고에 없는 물건은 거절한다. 허용 물건 목록은 규칙을 만들 때 넘긴다(아래 "빌더 몫").
- Esc 내려놓기: 클라이언트가 창고 자취를 따로 처리하지 않고 항상 `ReturnItem`을 보낸다. 지금 규칙이 이미 자취의 `Storage`에서 손만 비운다.
- 장소 상호작용 `Interact`: 손 조건을 호스트가 다시 본다. 번=Bun, 패티=Meat, 손질=Veggie, 설거지=DirtyPlate, 서빙=Burger. 쌓기는 손 조건이 없다(지금과 같다). 문구는 지금 클라이언트 문구를 그대로 쓴다.
- 미니게임 세션을 열 때(번, 패티, 손질, 설거지) 손의 물건을 세션에 옮겨 담고 손을 비운다. 설거지 `Amount`는 손의 접시 수다(지금처럼 0이 아님). 서빙은 수락 시 손을 비운다.
- 세션이 닫힐 때 손 되돌림:

| 닫힘 | 번, 패티, 손질 | 설거지 |
|---|---|---|
| 끝까지 함(`Complete`, 교정 포함) | 돌려주지 않음 | 돌려주지 않음(다 닦음) |
| 나감(`Leave`, 시작 실패, 연결 끊김 `AbandonSessions`) | 담았던 물건과 자취를 돌려줌 | 닦지 못한 접시(`Amount - 인정한 수`)를 자취와 함께 돌려줌 |
| 결과 거부 | 돌려주지 않음(지금과 같음) | 인정 0장이므로 담은 접시를 모두 돌려줌 |

  설거지 거부 때 접시를 돌려주는 것은 지금과 다르다. 지금 돌려주지 않는 이유는 "접시 수를 클라이언트가 정해서"였는데, 이제 호스트가 정하므로 돌려줘도 접시를 만들어 낼 수 없다. `MULTIPLAYER_PLAN.md`의 해당 한계 문구를 고친다.
- 미니게임 세션이 열려 있는 플레이어의 손 변경 요청(공용 자리, 창고, 되돌리기)은 거절한다. 세션이 닫힐 때 돌려줄 손이 비어 있어야 하기 때문이다.
- `MaxPlatesPerWash` 등 기존 상한은 그대로 둔다.

### 명령 경로: `IKitchenCommands`

- `UseSpot(spot, onResponse)`, `ReturnItem(onResponse)`, 새 `UseStorage(item, onResponse)`. 손과 자취 인자를 뺀다.
- `HostCommands`는 `HostPlayerId`로 규칙을 바로 부른다. `ClientCommands`는 요청을 보내고 응답을 기다린다(한 번에 하나, 지금과 같음).

### 화면 반영

- `PlayerAvatar`의 손은 표시용 사본이 된다. 내 캐릭터와 상대 캐릭터 모두 `KitchenState.Changed` 때 상태의 손으로 맞춘다. 맞추는 곳은 `NetworkGame`(혼자 하기, 호스트, 클라이언트 모두 이 컴포넌트가 있다).
- 장소 코드(`ItemStorage`, `ItemSpots.Apply`, `MiniGameStation`, `ServeStation`)는 더 이상 `SetHeld`를 부르지 않는다. 설거지는 `outcome.Amount`를 접시 수로 쓴다.
- 호스트 쪽은 규칙이 바로 상태를 바꾸므로 같은 프레임에 반영된다. 클라이언트는 응답 직전 스냅샷으로 반영된다(지금도 응답 전에 스냅샷을 먼저 보낸다).

### 네트워크

- `ItemRequest`: 모드, 자리, 창고 물건만 싣는다(손, 자취 제거). 창고는 새 모드로 같은 메시지를 쓴다.
- `ItemResponse`: 수락 여부와 이유만 싣는다(손, 자취 제거).
- `PlayerState`(UDP): `Held` 제거. 상대 손은 스냅샷으로 그린다.
- `ClientHeld` 메시지 제거. `MatchStart`의 `Held`, `Trail` 제거.
- `StateSnapshot`: 손 배열 추가. 스냅샷 크기 테스트는 손이 늘어도 64KB 안에 드는지 그대로 본다.
- `NetPeer.ProtocolVersion` 15 -> 16.

### 재접속

- `PlayerSlotRecord`의 손 기억(`Held`, `Trail`, 세션 직전 물건, `OnSessionOpened`/`OnSessionClosed`/`OnLeft`의 손 부분)을 지운다. 손은 `KitchenState`에 남아 있고, 나갈 때 `AbandonSessions`가 세션의 물건을 손에 돌려준다. 위치 기억은 그대로 둔다.
- 다시 들어오면 첫 스냅샷에 손이 들어 있다. `RemotePlayerView.ResetTo`는 손 인자 대신 상태의 손을 쓴다.

### 테스트

- `KitchenRulesTests`: 바뀐 시그니처에 맞춘다. 새 테스트: 창고 집기와 되돌리기, 손 조건 거절, 세션 시작 시 손 소모, 나가기와 끊김 시 되돌림(설거지 부분 포함), 설거지 거부 시 접시 되돌림, 세션 중 손 변경 거절, 클라이언트가 손을 주장할 수 없음(요청에 손이 없음).
- `NetMessages` 왕복: 손이 든 스냅샷, 새 `ItemRequest`.
- `Tools/Network Test` E2E의 가짜 클라이언트 요청 형식을 맞춘다.

## 빌더 몫 (설계자가 정한 기본값, 바꿔도 된다)

- 창고 허용 물건 목록: 호스트(와 혼자 하기)가 `StartMatch` 때 씬의 `ItemStorage.All`에서 모아 규칙에 넘긴다. 두 쪽 씬이 같다는 전제는 기존 레시피/설정과 같다.
- 손 조건 문구는 클라이언트 `PlayerReason` 문구를 그대로 복사해 쓴다. 두 곳을 하나로 합치는 정리는 하지 않는다(리팩터링 금지).
- `ItemOutcome.Held`/`Trail` 필드는 규칙 내부에서 계속 써도 되지만 메시지에는 싣지 않는다.
- `MULTIPLAYER_PLAN.md`의 메시지 표, 한계 목록, 결정 표("손의 물건: 호스트")를 고친다. 작업 로그는 `Docs/WorkLogs/README_KSW.md` 끝에 추가한다.

## 알려진 한계

- 클라이언트는 창고, 공용 자리, 장소에서 왕복 지연만큼 늦게 손이 바뀐다(공용 자리와 장소는 지금도 같다).
- 상호작용 거리는 여전히 검증하지 않는다. 멀리서 창고를 쓰는 조작은 막지 못한다.
