# 인게임 메시지 HUD 구현 계획

작성일: 2026-12-04. 상태: 구현함 (작업 로그 2026-12-04 "인게임 메시지 HUD" 참고).

## 1. 목표

주방 씬(`Main.unity`) 좌상단에 검정 글자로 시스템 메시지를 띄운다. 지금 띄울 메시지는 세 가지다.

| 종류 | 문구 | 언제 | 누구 화면 |
|---|---|---|---|
| 연결 끊김 | 플레이어와의 연결이 끊겼습니다. | 판 도중이나 결과창에서 비호스트가 나감 | 호스트 |
| 미니게임 오류 | 미니게임 중 오류가 발생했습니다. | 시간 창 위반, 기록이 없거나 깨짐으로 결과를 반영하지 않음 | 호스트, 비호스트 |
| 비정상 접근 | 비정상적인 접근이 감지되었습니다. | 조작된 결과(주장 교정, 불가능한 입력)나 깨진 패킷 감지 | 호스트, 비호스트 |

## 2. 현재 구조에서 확인한 것

- `GameManager.Notify(string)` -> `GameManager.Message` 이벤트가 있지만 **구독하는 곳이 없다**. `KitchenHud` 주석대로 예전 영어 알림 표시는 지워졌다.
- `Notify`에는 장소 거절 사유, 서빙 문구, `CONNECTION UNSTABLE...`, `TAMPER MODE`, `RESULT CORRECTED - ...` 같은 영어 개발용 문구가 계속 흘러간다. 새 HUD가 `Message`를 그대로 구독하면 이 문구가 전부 화면에 뜬다.
- 연결 끊김: 호스트의 `NetworkGame.OnRemoteLeft`가 처리하고 `Game.Notify(RemoteLeftText)`만 부른다. 판 시작 전에 끊기면 `NetworkSession`이 메뉴로 돌아가므로 주방 HUD 대상이 아니다.
- 미니게임 판정: `KitchenRules.CompleteVerified` / `LeaveVerified`가 `CompletionReport`를 돌려주고, `NetworkGame.SendVerified`가 호스트 로그, 호스트 `Notify`, 클라이언트 `Notify` 패킷을 처리한다.
- 판정 종류는 지금 `VerifyVerdict`(Accepted / Corrected / Rejected)와 사유 **문자열**뿐이다. "오류"와 "조작"을 가르려면 사유 문자열을 비교해야 하는데, 이는 깨지기 쉽다.
  - 오류 쪽 사유: `PLAYED LONGER THAN THE SESSION`, `RESULT ARRIVED TOO LATE`(시간 창), `NO INPUT LOG`(코덱이 깨진 기록을 null로 읽음), `WRONG LOG TYPE`, `WRONG LOG`, `BROKEN LOG`
  - 조작 쪽 사유: `Corrected` 전부, 그리고 `PRESS TIME OUT OF RANGE`, `SCRUBBED TOO FAST`, `CHOPPED TOO FAST`, `INGREDIENT USED UP` 등 값이 불가능한 기록
- 깨진 패킷: `NetworkGame.HandleMessage`가 `EndOfStreamException`/`IOException`을 잡아 경고 로그만 남긴다.

## 3. 설계

### 3.1 메시지 종류는 enum으로, 문구는 한곳에

- `Core/AlertKind.cs` (새 파일, Unity 비의존)
  ```csharp
  public enum AlertKind : byte
  {
      PlayerDisconnected = 0,
      MiniGameError = 1,
      AbnormalAccess = 2,
  }
  ```
  네트워크로 보낼 때 byte 하나로 보내 문구 대신 종류만 오가게 한다(언어를 바꿔도 프로토콜이 그대로다).
- `Kitchen/AlertTexts.cs` (새 파일): `AlertKind` -> 한국어 문구. 세 문구를 상수로 둔다.

### 3.2 기존 Notify와 분리된 채널

- `GameManager`에 `public event Action<AlertKind> AlertRaised;`와 `public void Alert(AlertKind kind)`를 추가한다.
- `Notify`/`Message`는 건드리지 않는다. 영어 개발용 문구가 새 HUD에 섞이지 않게 하려는 것이다. 이 영어 문구를 정리할지는 이번 범위 밖이다.

### 3.3 MessageHud

- `Kitchen/MessageHud.cs` (새 파일, `BurgerCoop.Kitchen`)
  - `Start`에서 `Game.AlertRaised` 구독, `OnDestroy`에서 해제.
  - UI는 `MatchResultScreen`처럼 코드에서 만든다: 붙은 Canvas 아래 좌상단 앵커(pivot 0,1) `VerticalLayoutGroup` 하나, 줄마다 `Text`. 씬에는 컴포넌트만 붙이면 되고 프리팹/씬 변경이 작다.
  - 글꼴: `MatchResultScreen`과 같은 `Font.CreateDynamicFontFromOSFont({"Malgun Gothic", "맑은 고딕", "Arial"})`. 한글이 확실히 나온다.
  - 색: `Color.black` 고정(인스펙터 기본값). 배경 판은 두지 않는다.
  - 동작
    - 새 메시지는 아래에 한 줄 추가, 최대 `maxLines`(기본 3)를 넘으면 가장 오래된 줄을 지운다.
    - 같은 종류가 이미 떠 있으면 줄을 늘리지 않고 표시 시간만 다시 채운다(조작 시도가 연달아 와도 화면이 도배되지 않게).
    - `holdSeconds`(기본 4) 동안 그대로, `fadeSeconds`(기본 0.5) 동안 알파가 줄어든 뒤 사라진다. `Time.unscaledDeltaTime`을 써서 결과창 등에서 멈추지 않게 한다.
  - 수치(`fontSize`, `margin`, `maxLines`, `holdSeconds`, `fadeSeconds`)는 `KitchenHud`와 같이 `[SerializeField]`로 둔다. 화면 연출 값이라 기존 HUD 관례를 따른다.
- 결과창(`MatchResultScreen`)이 HUD 위를 덮는지 정렬 순서를 확인하고, 연결 끊김 문구가 결과창 위에서도 보이도록 HUD Canvas의 `sortingOrder`를 결과창보다 높게 둘지 정한다(아래 6절).

### 3.4 판정을 종류로 구분 (Core / Verification)

사유 문자열 비교 대신 판정 단계에서 분류를 함께 돌려준다.

- `IMiniGameVerifier.cs`
  ```csharp
  public enum VerifyFault : byte
  {
      None = 0,
      Timing = 1,     // 시간 창 위반
      BrokenLog = 2,  // 기록 없음, 종류 불일치, 형식 깨짐
      Tampered = 3,   // 기록은 읽히지만 값이 불가능하거나, 주장이 재현과 다름
  }
  ```
  `VerifyResult`에 `Fault` 필드 추가.
- `ReplayResult.Invalid(error)`는 기본 `Tampered`로 두고, 형식 문제인 곳(`WRONG LOG`, `BROKEN LOG`)만 `ReplayResult.Broken(error)`로 바꾼다.
- `MiniGameVerifierSet.Verify`
  - `log == null`, `WRONG LOG TYPE` -> `BrokenLog`
  - `window.Check` 위반 -> `Timing`
  - `replay.Valid == false` -> replay가 준 분류
  - `Corrected` -> `Tampered`
- `CompletionReport`에 `public AlertKind? Alert`(또는 `Fault`를 그대로 노출하고 `NetworkGame`에서 매핑)를 둔다. 추천은 Core에 `AlertKind`가 있으므로 `KitchenRules.Report`에서 `Fault -> AlertKind`로 바꿔 넣는 것이다.
  - `Timing`, `BrokenLog` -> `MiniGameError`
  - `Tampered` -> `AbnormalAccess`

### 3.5 네트워크

- `NetMessageType.Alert = 13` (호스트 -> 클라이언트, 본문은 `AlertKind` byte 하나). `NetMessages.Alert(kind)` / `ReadAlert(reader)` 추가.
- 범위 밖 값은 무시한다(조작된 호스트 패킷 대비, `Enum.IsDefined`).
- 메시지 형식이 바뀌므로 `NetPeer.ProtocolVersion` 14 -> 15.

### 3.6 인게임 연결 지점 (`NetworkGame`)

| 위치 | 변경 |
|---|---|
| `OnRemoteLeft` (호스트) | `Game.Alert(AlertKind.PlayerDisconnected)` 추가. 판 도중과 결과창 모두. 기존 `Notify`는 로그 용도로 남긴다. |
| `SendVerified` (호스트) | `report.Alert`가 있으면 호스트 `Game.Alert(...)`와 클라이언트 `SendReliable(NetMessages.Alert(...))`. 기존 `[Verify]` 로그는 유지. |
| `HandleMessage`의 깨진 패킷 catch | 호스트일 때 `AbnormalAccess`를 호스트에 띄우고 클라이언트에도 보낸다. 클라이언트는 호스트 패킷을 의심하지 않는다(로그만). |
| `DispatchOnClient` | `case NetMessageType.Alert: Game.Alert(NetMessages.ReadAlert(reader));` |

`KitchenRules`/`KitchenState`는 상태 변경 규칙이 그대로라 손대지 않는다(3.4의 보고 필드만 추가).

### 3.7 씬

- `Main.unity`의 HUD Canvas(골드, 시간과 같은 Canvas)에 `MessageHud` 컴포넌트를 붙인다.
- 좌상단에 이미 있는 요소(주문 레일 등)와 겹치는지 확인하고, 겹치면 `margin`으로 아래로 내린다.

## 4. 작업 순서

1. `AlertKind`, `AlertTexts`, `GameManager.Alert`/`AlertRaised` 추가.
2. `MessageHud` 구현, `Main.unity`에 붙이기. 에디터에서 임시 호출(예: 컨텍스트 메뉴 `[ContextMenu("Test Alert")]`)로 모양 확인.
3. `VerifyFault` 분류 추가, 검증기 5종의 형식 오류 지점을 `Broken`으로 바꾸기, `CompletionReport`에 알림 종류.
4. `NetMessageType.Alert`, 코덱, `ProtocolVersion` 15.
5. `NetworkGame` 연결 지점 4곳.
6. 테스트와 확인(5절), 작업 로그 기록.

## 5. 테스트와 확인

- `MiniGameVerifierTests`에 분류 테스트 추가
  - 시간 창 위반 -> `Timing`, `log == null` -> `BrokenLog`, `BROKEN LOG` -> `BrokenLog`
  - `SCRUBBED TOO FAST` 등 불가능 값 -> `Tampered`, 주장 부풀림(교정) -> `Tampered`
  - 정상 기록 -> `None`
- `KitchenRulesTests`: `CompleteVerified` 보고의 알림 종류.
- 직렬화: `NetMessages.Alert` 왕복, 범위 밖 byte 무시.
- `NetworkE2E`: `Host Catches Tampered Results`에서 호스트가 `AbnormalAccess`를 띄웠는지(`AlertRaised` 기록) 확인.
- 수동 확인 (2인)
  - 비호스트 창 닫기 -> 호스트 좌상단 "플레이어와의 연결이 끊겼습니다."
  - F9 `InflateClaim` -> 호스트 "비정상적인 접근이 감지되었습니다."
  - F9 `FakeBunTime` -> 범위 밖 누름 시각이라 `Tampered`로 분류되어 양쪽에 "비정상적인 접근이 감지되었습니다."
  - 미니게임 도중 클라이언트를 일시정지해 `RESULT ARRIVED TOO LATE`를 유도 -> 양쪽 "미니게임 중 오류가 발생했습니다."

## 6. 결정 (2026-12-04 사용자)

1. 비정상 접근 문구는 호스트와 비호스트 양쪽에 띄운다.
2. 결과창 위에도 메시지를 띄운다. HUD Canvas의 정렬 순서를 결과창보다 높게 둔다.
3. "미니게임 오류" 시연용 변조 모드는 추가하지 않는다.
4. 교정(Corrected)은 비정상 접근으로 본다(정상 클라이언트는 같은 Logic이라 생기지 않는다).

## 7. 범위 밖

- 기존 영어 `Notify` 문구(장소 거절 사유, 서빙 문구, 연결 불안정 등)의 한국어화나 표시. 필요하면 `AlertKind`에 종류를 더해 같은 HUD로 옮길 수 있다.
- 클라이언트 쪽에서 호스트와 끊겼을 때의 안내(지금은 메뉴로 돌아간다).
