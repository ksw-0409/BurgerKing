# 2인 협동 멀티 구상 (서버 / 동기화 / 패킷)

> 작성일 2026-10-25 · 아직 구현 전 구상 단계. 오늘 작업 내역은 [README_KSW.md](README_KSW.md) 참고.

## 배경
지금 게임은 1인 로컬이다. 2인 협동(같은 주방을 둘이 나눠 쓰는 오버쿡 스타일)으로 만들 때 누가 무엇을 결정하고 어떤 패킷을 주고받을지 정리한다.
다행히 코드가 이미 멀티를 염두에 두고 짜여 있다:
- `KitchenState`는 유니티 의존이 없고, 상태 변경이 전부 명령 메서드(`TryTakeTicket`, `TryClaim`, `CompleteStep`, `ReleaseClaim`, `TryServe`, `RecoverPlates`, `AddPrep`)로만 일어난다 → **서버가 이걸 그대로 들고 있으면 된다.**
- 미니게임 로직(`PattyGrillLogic`, `StackAssemblyLogic`, `DishWashLogic`, `PrepChopLogic` …)도 순수 C#이고, 패티는 `SetSeed`, 설거지/손질은 `ProgressChanged` 이벤트가 이미 있다.
- `MiniGameResult`(type, stars, accuracy, value)는 직렬화하기 쉬운 값 타입, `PlayerSnapshot`(위치, 활동)도 이미 있다.

---

## 1. 권한 구조 (누가 결정하나)

**호스트(서버) 권한 + 미니게임은 각자 로컬**

| 대상 | 결정하는 쪽 | 이유 |
|---|---|---|
| 주방 상태 (돈, 접시, 손질 게이지, 주문서, 주문 진행, 선점) | **서버** | 둘이 같은 주문/접시를 동시에 건드리는 충돌을 서버가 순서대로 처리 |
| 주문서 생성 타이머, 레시피 랜덤 | **서버** | 랜덤이 한 곳에서만 돌아야 둘이 같은 주문을 본다 |
| 미니게임 진행 (게이지, 연타, 드래그) | **플레이하는 클라이언트** | 입력 반응이 즉각적이어야 함. 협동이라 치팅 동기가 낮다 |
| 미니게임 결과 채점 | 쌓기는 **서버가 재계산**, 나머지는 클라 결과 신뢰 | 쌓기는 쌓은 재료 목록만 보내면 서버가 `StackAssemblyLogic.EditDistance`로 바로 계산 가능 |
| 플레이어 이동 | **각자 클라이언트** (서버는 중계) | 협동 게임이라 내 캐릭터는 바로 움직여야 함 |

- 추천 기술: Unity **Netcode for GameObjects + Unity Transport (+ Relay/Lobby)**, 한 플레이어가 호스트. (`com.unity.multiplayer.center`는 이미 설치됨)
- 나중에 전용 서버가 필요하면 `KitchenState`/로직 클래스가 유니티 의존이 없어서 **.NET 콘솔 서버로 그대로 옮길 수 있다.** 그래서 패킷은 NGO 전용 타입 말고 일반 struct로 정의해 둔다.

---

## 2. 게임 흐름 (예: 패티)

```
클라A: GRILL 앞에서 Space
  → [C→S] InteractRequest(reqId, stationId=GRILL)
서버: state.TryClaim(Patty) → 가장 오래된 주문 #3 선점, claimedBy=A
  → [S→A] InteractResult(reqId, Ok, sessionId=17, PattyConfig{seed, doneness=Medium})
  → [S→All] StepClaimed(#3, Patty, A)          // B 화면 HUD에 "PATTY ..." 표시
클라A: 미니게임 로컬 진행 (seed로 성공 구간 결정)
  → [C→S] MiniGameResult(sessionId=17, stars=2, accuracy=0.7)
서버: state.CompleteStep(#3, Patty, 2)
  → [S→All] StepCompleted(#3, Patty, 2)
```

동시에 둘이 같은 단계를 누르면 서버가 먼저 온 요청에 가장 오래된 주문을 주고, 나중 요청에는 그다음 주문을 주거나 `NoOrderWaiting`으로 거절한다.

---

## 3. 패킷 목록

### 클라이언트 → 서버

| 패킷 | 내용 | 빈도 |
|---|---|---|
| `JoinRequest` | 버전, 닉네임, 설정 해시(KitchenSettings/레시피가 같은지 확인) | 1회 |
| `Ready` | 준비 완료 | 1회 |
| `PlayerState` | 위치(x,y), 이동 방향, `PlayerActivity`, seq | 15~20Hz |
| `InteractRequest` | reqId, stationId | 상호작용 시 |
| `MiniGameResult` | sessionId, type, stars, accuracy, value, **쌓기면 쌓은 재료 목록(byte[])** | 미니게임 끝 |
| `MiniGameProgress` | sessionId, progress01 (설거지/손질만) | 4~5Hz (다른 사람 화면 게이지용) |
| `MiniGameLeave` | sessionId, 부분 결과 (닦은 접시 수 / 다진 인분 수) | Esc 시 |
| `Ping` | 시간 | 1Hz |

> 상호작용은 "무엇을 할지"를 보내지 않고 **어느 장소에서 눌렀는지만** 보낸다. 무엇을 할지(선점할 단계, 설거지 접시 수 등)는 서버가 `MiniGameStation`과 같은 규칙으로 정한다.

### 서버 → 클라이언트

| 패킷 | 내용 |
|---|---|
| `Welcome` | 내 playerId, 판 시드, 시작 시각, 제한 시간 |
| `FullSnapshot` | 전체 상태 (접속/재접속/버전 어긋날 때) — 아래 4번 |
| `InteractResult` | reqId, 결과(Ok / 거절 사유 `ClaimResult` + 문구), Ok면 sessionId + 미니게임 설정 |
| 상태 이벤트 (모두에게, 각각 `stateVersion` 포함) | `TicketAdded(recipeId, doneness)`, `OrderTaken(orderId, recipeId, by)`, `StepClaimed(orderId, step, by)`, `StepCompleted(orderId, step, stars)`, `ClaimReleased(orderId, step)`, `Served(orderId, stars, grade, payout, by)`, `PlatesChanged(clean, dirty)`, `PrepChanged(servings)`, `MoneyChanged(money)` |
| `PlayerStates` | 다른 플레이어 위치/활동 중계 |
| `StationOccupancy` | stationId, 사용 중인 playerId, progress01 (설거지/손질 게이지 표시) |
| `Notify` | 안내 문구 (`SERVED #3 GRADE A +25` 등) |
| `MatchEnd` | 총 매출, 서빙 수, 등급 분포 |

**미니게임 설정 (`InteractResult` 안)**

| 미니게임 | 보내는 값 |
|---|---|
| 번 | seed |
| 패티 | seed, doneness |
| 쌓기 | recipeId (또는 재료 목록), 제한 시간 |
| 설거지 | 닦을 접시 수 |
| 손질 | 다질 인분 수 |

---

## 4. 상태 스냅샷 구조 (전부 합쳐도 수백 바이트)

```
FullSnapshot {
  stateVersion, timeLeft
  money, cleanPlates, dirtyPlates, prepServings, servedCount
  tickets[]   : recipeId              // 레시피는 menu 인덱스로 보낸다 (설정 해시로 같은지 확인)
  orders[]    : orderId, recipeId,
                stars[3]     (-1 = 아직),
                claimedBy[3] (0 = 없음),
                plateReserved, prepReserved
  players[]   : playerId, pos, activity, occupiedStation
}
```
- 이벤트를 받을 때 `stateVersion`이 1씩 오르는지 보고, 건너뛰면 `FullSnapshot`을 다시 요청한다.
- `RecipeInfo`는 보내지 않고 recipeId만 보낸다. 양쪽이 같은 `KitchenSettings.menu`를 갖고 있다.

---

## 5. 코드에서 바꿔야 할 곳

1. **명령 경로 분리** — 지금은 `Station.Interact`가 `game.State`를 직접 바꾼다.
   `IKitchenCommands` 인터페이스를 두고 `LocalKitchenCommands`(지금 1인 동작 그대로) / `NetworkKitchenCommands`(패킷 전송)로 나눈다. 장소 규칙(`MiniGameStation.CanInteract`/`Interact` 로직)은 서버 쪽 `KitchenRules`로 옮겨 양쪽이 같이 쓴다.
2. **선점에 플레이어 기록** — `Order.claimed[]`를 bool → playerId로. 접속이 끊긴 플레이어의 선점은 `ReleaseClaim`으로 풀고 접시/손질을 돌려준다.
3. **장소 점유** — 장소 하나에 한 명만(설거지통/도마를 둘이 같이 못 씀). 서버가 `stationId → playerId`를 관리. 이게 협동 병목을 더 살린다.
4. **응답 대기** — 지금은 Space 즉시 미니게임이 뜬다. 멀티에서는 `InteractResult(Ok)`를 받은 뒤 `MiniGameSession.Begin`. 대기 중엔 이동만 잠그고 아주 짧은 로딩 표시. (호스트 LAN/Relay면 수십 ms라 체감 거의 없음)
5. **주문서 타이머와 랜덤은 서버만** — `KitchenGame.Update`의 `ticketTimer`/`PickRecipe`는 서버에서만 돌고, 클라는 `TicketAdded`만 받는다.
6. **상태 반영** — 클라는 이벤트로 로컬 `KitchenState` 복사본을 갱신하고 `Changed`를 쏜다 → 기존 HUD/주문서 팝업/계산서는 그대로 동작.
7. **다른 플레이어 표시** — `PlayerSnapshot`을 받아 원격 아바타를 보간 이동. 머리 위에 `PlayerActivity` 아이콘(굽는 중, 설거지 중…).
8. **설거지/손질 진행 공유** — 이미 있는 `ProgressChanged` 이벤트를 구독해 `MiniGameProgress`로 보낸다 → 다른 사람이 장소 위 게이지를 본다.

---

## 6. 생각해 둘 예외 상황
- **둘이 동시에 마지막 접시를 쓰려 할 때** → 서버가 순서대로 처리, 늦은 쪽은 `NoCleanPlate`.
- **미니게임 중 접속 끊김** → 선점 해제, 접시/손질 반환, 장소 점유 해제.
- **설거지 시작 후 다른 사람이 서빙해서 더러운 접시가 늘어남** → 시작할 때 수를 고정해서 넘기고, 서버 `RecoverPlates`가 이미 최대치로 자르니 문제 없음. 손질도 `AddPrep`가 같은 방식.
- **결과 위조** → 쌓기는 서버가 재계산, 별은 0~3으로 이미 보정(`Order.Complete`), sessionId가 맞는 사람의 결과만 받는다.
- **호스트 이탈** → 처음엔 판 종료로 단순하게 처리.

---

## 7. 단계별 진행 추천
1. `IKitchenCommands`로 명령 경로 분리 (1인 모드 그대로 동작 확인)
2. NGO 호스트/클라 연결 + 플레이어 위치 동기화
3. 상호작용 요청/응답 + 상태 이벤트 + FullSnapshot
4. 미니게임 결과/중도 이탈/진행도 공유
5. 끊김 처리, 장소 점유, 원격 플레이어 활동 표시
6. Lobby/Relay로 인터넷 매칭

## 검증 방법 (구현 단계에서)
- ParrelSync나 빌드 + 에디터로 2 클라이언트 실행
- 같은 단계 동시 상호작용, 접시 0장 경합, 미니게임 중 강제 종료 시 상태가 양쪽에서 같은지 `stateVersion`과 HUD로 확인
