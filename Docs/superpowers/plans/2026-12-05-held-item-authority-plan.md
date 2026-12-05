# 손에 든 물건 호스트 권한 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 두 플레이어의 손(물건, 개수, 자취)을 호스트 `KitchenState`가 원본으로 갖고, 모든 손 변경을 `KitchenRules`가 판정하며, 클라이언트는 스냅샷으로만 손을 받는다.

**Architecture:** `KitchenState`에 플레이어별 손 배열을 두고 스냅샷에 싣는다. `KitchenRules`의 손 관련 API가 playerId를 받아 상태의 손을 읽고 바꾼다(요청에 손이 없음). 화면의 `PlayerAvatar` 손은 `NetworkGame`이 `State.Changed` 때 상태에서 복사하는 표시용 사본이 된다.

**Tech Stack:** Unity 6 (6000.3.24f1), C#, NUnit EditMode 테스트, 직접 만든 TCP/UDP 전송.

**Spec:** `Docs/superpowers/specs/2026-12-05-held-item-authority-design.md`

## Global Constraints

- 수정 범위는 손에 든 물건 동기화로 한정한다. 위치, 이동, 점유 스냅샷, 관련 없는 리팩터링은 하지 않는다.
- `KitchenState`, `KitchenRules`, 미니게임 Logic/검증기, 전송 계층은 Unity에 의존하지 않는다.
- `NetPeer.ProtocolVersion` 15 -> 16.
- 플레이어 번호: 호스트(혼자 하기 포함) 0 = `HostCommands.HostPlayerId`, 클라이언트 1 = `NetworkGame.ClientPlayerId`.
- 한국어 주석, "왜"를 설명. 이모지 금지. UTF-8. 커밋은 사람이 한다(각 Task의 커밋 단계는 생략하고 변경만 남긴다).
- 손 조건 문구는 클라이언트 `MiniGameStation.PlayerReason`/`ServeStation.PlayerReason` 문구를 그대로 쓴다.

## Review Focus

1. 미니게임 시작 실패(`Session.Begin`이 false)에서 재료가 사라지지 않아야 한다 -> `SubmitLeave`가 호스트에서 재료를 돌려준다 (Task 2 `LeaveReturnsConsumedItem`).
2. 설거지 접시 수를 클라이언트가 부풀릴 수 없어야 한다 -> 기록의 접시 수가 세션 수량과 다르면 거부, 호스트 자신의 값도 수량으로 자른다 (Task 2 `DishCannotWashMoreThanCarried`, `DishLogWithOtherPlateCountIsRejected`).
3. 미니게임 중인 플레이어의 손 변경이나 두 번째 상호작용은 거절되어야 한다(돌려줄 손이 비어 있어야 함) (Task 2 `HandIsLockedDuringSession`).
4. 연결이 끊기면 열린 세션의 재료가 손으로 돌아오고 스냅샷으로 재접속한 클라이언트에 보인다 (Task 2 `AbandonReturnsItemToHand`, Task 1 `SnapshotCarriesHands`).
5. 자취가 빈 손에서 Esc는 지금처럼 손만 비운다 (Task 2 `PutBackWithoutTrailDropsItem`).

---

### Task 1: 상태와 스냅샷에 손

**Files:**
- Modify: `Assets/Scripts/Core/KitchenState.cs`, `Assets/Scripts/Core/KitchenSnapshot.cs`
- Test: `Assets/Tests/Editor/KitchenRulesTests.cs`

**Interfaces:**
- Produces:
  - `public const int PlayerCount = 2;` (KitchenState)
  - `ItemStack HeldOf(int playerId)`, `ItemSpot[] TrailOf(int playerId)` (범위 밖이면 Empty)
  - `void SetHeld(int playerId, ItemStack stack, ItemSpot[] trail)` — 빈손이면 자취도 Empty, 값이 바뀌면 `Changed`
  - `KitchenSnapshot.Hands : HandSnapshot[]`, `public class HandSnapshot { ItemStack Held; ItemSpot[] Trail; }`

- [ ] **Step 1: 테스트** `SnapshotCarriesHands`: 호스트 상태에서 `SetHeld(1, (DirtyPlate,3), [PlateReturn])`, `SetHeld(0, (Bun,1), [Storage])` 후 새 상태에 `ApplySnapshot` -> 두 손과 자취가 같다. `SetHeldEmptyClearsTrail`: 빈 손이면 `TrailOf`가 비어 있다.
- [ ] **Step 2: 구현**, `CreateSnapshot`/`ApplySnapshot`이 손을 복사한다(배열은 복제).

### Task 2: 규칙이 손을 판정

**Files:**
- Modify: `Assets/Scripts/Core/KitchenRules.cs`, `Assets/Scripts/MiniGames/Verification/DishVerifier.cs`
- Test: `Assets/Tests/Editor/KitchenRulesTests.cs`, `Assets/Tests/Editor/MiniGameVerifierTests.cs`

**Interfaces:**
- Consumes: Task 1의 `HeldOf/TrailOf/SetHeld`.
- Produces (기존 `UseSpot(spot, held, trail)`, `UseSpot(spot, CarryItem)`, `UseSpot(spot, ItemStack)`, `ReturnItem(held, trail)`는 제거):
  - `ItemOutcome UseSpot(int playerId, ItemSpot spot)`
  - `ItemOutcome ReturnItem(int playerId)`
  - `ItemOutcome UseStorage(int playerId, CarryItem item)`
  - `void SetStorageItems(IEnumerable<CarryItem> items)` — 창고에서 꺼낼 수 있는 물건
  - `public const string BusyReason = "FINISH THE MINI-GAME FIRST";`, `public const string NotInStorageReason = "NOT IN STORAGE";`
  - `public static string HandReason(StationId station, CarryItem held)` — 번 Bun, 패티 Meat, 손질 Veggie, 설거지 DirtyPlate, 서빙 Burger, 그 밖은 null. 문구는 클라이언트 것과 같다.
- 동작:
  - 손 변경(공용 자리, 창고, 되돌리기)과 `Interact`는 그 플레이어의 세션이 열려 있으면 `BusyReason`으로 거절.
  - `Interact`: 기존 판정 다음에 `HandReason`. 세션을 여는 번/패티/손질/설거지는 손을 세션(`Session.Held`, `Session.Trail`)에 옮기고 손을 비운다. 설거지 `Amount` = 손의 접시 수. 서빙 수락 시 손을 비운다.
  - 닫힘: `Apply`는 돌려주지 않는다. 설거지는 `min(value, session.Amount)`장만 닦는다. `Release(session, partial)`은 번/패티/손질이면 담은 물건을, 설거지면 `Amount - 인정한 수`장을 자취와 함께 손에 돌려준다(쌓기는 손 없음). 거부는 번/패티/손질만 돌려주지 않는다: `CompleteVerified` 거부는 `Release`를 부르되 번/패티/손질 재료는 돌려주지 않는 경로를 쓴다(설거지는 모두 돌려줌). `Leave`/`AbandonSessions`/`LeaveVerified`는 `Release`로 돌려준다.
  - `ReturnItem(playerId)`: 빈손이면 거절, 자취가 비면 손만 비우고 수락, 그 밖은 기존 되돌리기 판정.
  - `UseStorage`: 허용 물건이 아니면 `NotInStorageReason`. 빈손이면 `(item,1)` 자취 `[Storage]`, 같은 물건 1개면 빈손, 그 밖은 `HANDS FULL`.
  - `DishVerifier.Replay`: `context.Amount > 0 && dish.Plates != context.Amount`이면 `ReplayResult.Invalid("PLATE COUNT MISMATCH")`.

- [ ] **Step 1: 테스트 수정** — 기존 테스트는 손을 `state.SetHeld`로 쥐여 주고 새 API를 쓴다. 헬퍼 `Hold(state, player, item, count = 1, trail = null)`, `Open(rules, state, player, station)`(필요한 물건을 쥐여 주고 `Interact`). 같은 플레이어가 두 세션을 동시에 여는 `AbandonFreesSinkBoardAndBunClaim`은 번 세션을 상대 플레이어로 바꾸지 않고, 클라이언트가 설거지만 열어 둔 상태로 나누어 확인한다. `PlayerSlotRecord` 테스트 2개와 `MatchStartRoundTrip`의 손 부분은 Task 4에서 정리.
- [ ] **Step 2: 새 테스트**
  - `StorageGivesAndTakesBack`: 허용 [Bun]. 빈손 -> Bun 1, 자취 [Storage]. 다시 -> 빈손. Veggie는 `NOT IN STORAGE`. Meat 들고 Bun 창고 -> `HANDS FULL`.
  - `StationNeedsItemInHand`: 빈손 번 -> `"NEED A BUN - PRESS E AT BUN STORAGE"`.
  - `SessionConsumesHand`: Bun 들고 번 수락 -> 손 비고, `Complete` 뒤에도 빈손.
  - `LeaveReturnsConsumedItem`: 손질 수락 후 `Leave` -> Veggie와 원래 자취.
  - `DishTakesCarriedPlatesAndReturnsUnwashed`: DirtyPlate 3 -> `Amount` 3, `Leave(…,1)` -> 깨끗한 접시 1, 손 DirtyPlate 2.
  - `DishCannotWashMoreThanCarried`: DirtyPlate 2, `Complete(…,3,9)` -> 출력 2장.
  - `HandIsLockedDuringSession`: 번 세션 중 `UseStorage`, `UseSpot`, `Interact(Stack)` 모두 `BusyReason`.
  - `AbandonReturnsItemToHand`: 클라이언트 패티 세션 후 `AbandonSessions(1)` -> 손 Meat.
  - `ServeEmptiesHand`: Burger 들고 서빙 -> 빈손.
  - `PutBackWithoutTrailDropsItem`: 자취 없이 Meat -> `ReturnItem` 수락, 빈손, 전달대 그대로.
  - `RejectedDishReturnsPlates` (VerifierTests): DirtyPlate 3, 불가능한 기록으로 `CompleteVerified` 거부 -> 손 DirtyPlate 3.
  - `RejectedBunKeepsHandEmpty` (VerifierTests): 거부 뒤 손이 비어 있다.
  - `DishLogWithOtherPlateCountIsRejected` (VerifierTests): 수량 2, 기록 3장 -> Rejected.
- [ ] **Step 3: 구현** 후 빌드(`dotnet build Assembly-CSharp-Editor.csproj`)와 테스트 실행.

### Task 3: 명령 경로와 장소

**Files:**
- Modify: `Assets/Scripts/Kitchen/IKitchenCommands.cs`, `ItemStorage.cs`, `IItemSpot.cs`, `MiniGameStation.cs`, `ServeStation.cs`, `PlayerAvatar.cs`(주석만), `Assets/Scripts/Core/GameManager.cs`, `Assets/Scripts/Network/ClientCommands.cs`

**Interfaces:**
- Consumes: Task 2 API.
- Produces: `IKitchenCommands.UseSpot(ItemSpot spot, Action<ItemOutcome>)`, `ReturnItem(Action<ItemOutcome>)`, `UseStorage(CarryItem item, Action<ItemOutcome>)`. `ClientCommands`는 `NetMessages.ItemRequest(id, mode, spot, item)`(Task 4)를 보낸다.

- [ ] **Step 1:** `HostCommands`는 `HostPlayerId`로 규칙 호출. 장소는 `SetHeld`를 부르지 않고 거절 문구만 띄운다. `ItemStorage.Use` -> `Commands.UseStorage(item, …)`(대기 중이면 무시). `ItemSpots.PutBack`은 항상 `ReturnItem`. `MiniGameStation`의 설거지 접시 수는 `outcome.Amount`, 나가기에서 손을 돌려주지 않는다. `ServeStation`은 손을 비우지 않는다.
- [ ] **Step 2:** `GameManager.StartMatch`가 authority일 때 `Rules.SetStorageItems`에 씬 `ItemStorage.All`의 물건을 넘긴다.
- [ ] **Step 3:** 빌드.

### Task 4: 네트워크와 화면 반영

**Files:**
- Modify: `Assets/Scripts/Network/NetMessages.cs`, `NetworkGame.cs`, `NetPeer.cs`, `Assets/Scripts/Core/PlayerSlotRecord.cs`, `Assets/Scripts/Kitchen/RemotePlayerView.cs`
- Test: `Assets/Tests/Editor/KitchenRulesTests.cs`, `Assets/Tests/Editor/NetworkE2E.cs`

**Interfaces:**
- Produces: `ItemRequestMode.Storage = 2`; `NetMessages.ItemRequest(int requestId, ItemRequestMode mode, ItemSpot spot, CarryItem storageItem)`; `ItemResponse`/`ReadItemOutcome`는 수락과 이유만; `PlayerStateMessage.Held`, `MatchStartMessage.Held/Trail`, `NetMessageType.ClientHeld`(값 12는 비워 둔다), `NetMessages.ClientHeld` 제거; 스냅샷에 손(개수 byte, 각 손 `WriteStack`+`WriteTrail`).

- [ ] **Step 1: 테스트** `SnapshotMessageCarriesHands`(직렬화 왕복), `ItemRequestRoundTrip`(Storage 모드와 물건). `MatchStartRoundTrip`에서 손 제거. `PlayerSlotRecord` 손 테스트 2개 삭제.
- [ ] **Step 2: 구현**
  - `NetworkGame`: 모든 모드에서 `State.Changed`에 `ApplyHands` 구독(내 캐릭터는 내 번호, 상대 캐릭터는 다른 번호의 손을 `PlayerAvatar.SetHeld(stack, trail)`). 호스트 `ItemRequest` 처리는 모드별로 `UseSpot(ClientPlayerId, spot)`/`ReturnItem`/`UseStorage`. `ClientHeld`, `ReportHeld`, `MatchStart`의 손, `clientRecord`의 손 갱신 제거.
  - `PlayerSlotRecord`: 손과 세션 기억 제거, 위치만 남긴다. `OnRemoteLeft`는 `AbandonSessions`만 부른다.
  - `RemotePlayerView.Push`에서 held 인자 제거, `ResetTo(position)`.
  - `NetPeer.ProtocolVersion = 16`.
  - `NetworkE2E`: 가짜 상대의 손은 상태에 직접 쥐여 준다(`Game.State.SetHeld(1, …)` / 가짜 호스트 `state.SetHeld(1, …)` 후 스냅샷). 재접속 확인은 스냅샷의 손으로 바꾼다.
- [ ] **Step 3:** 빌드와 테스트.

### Task 5: 문서와 마무리

- [ ] `MULTIPLAYER_PLAN.md`: 결정 표에 "손의 물건: 호스트", 메시지 표(ItemRequest, ItemResponse, PlayerState, MatchStart, ClientHeld 제거), 재접속 절, 한계(손 검증 없음, 설거지 거부 시 접시 손실) 수정, ProtocolVersion 16.
- [ ] `Docs/WorkLogs/README_KSW.md` 끝에 작업 기록.
- [ ] 전체 빌드, 테스트, `git status`로 관련 없는 변경이 없는지 확인.
