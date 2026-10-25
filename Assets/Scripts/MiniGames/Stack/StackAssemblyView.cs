using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // 로직 값을 UI에 반영만 한다. 재료는 슬롯(타입 + 버튼 + 스프라이트/색)으로 정의하므로
    // 도트 스프라이트로 바꿀 때는 인스펙터에서 스프라이트만 끼우면 된다.
    public class StackAssemblyView : MonoBehaviour
    {
        [Serializable]
        public class IngredientSlot
        {
            public IngredientType type;
            public Button button;
            [Tooltip("버튼 위 재료 아이콘")] public Image icon;
            [Tooltip("숫자키 번호 표시 (선택)")] public Text keyLabel;
            [Tooltip("접시에 쌓일 때/주문서에 보일 스프라이트. 비워두면 단색 네모")] public Sprite stackSprite;
            public Color stackColor = Color.white;
            public Vector2 stackSize = new Vector2(220f, 70f);
            [Tooltip("한 판에 쓸 수 있는 횟수. 0이면 제한 없음(버튼이 유지됨), 1 이상이면 다 쓴 뒤 버튼이 사라진다")]
            [Min(0)] public int maxUses = 0;
        }

        [Header("재료 버튼 (끌어서 접시 영역에 놓는다)")]
        [SerializeField] private IngredientSlot[] slots;
        [Tooltip("버튼을 그냥 클릭해도 재료가 들어가게 할지. 기본은 드래그 앤 드롭만")]
        [SerializeField] private bool allowClick = false;
        [Tooltip("재료 버튼에 숫자키 번호를 보여줄지. 숫자키 입력을 켰을 때만 의미가 있다")]
        [SerializeField] private bool showKeyLabels = false;

        [Header("접시와 쌓기")]
        [SerializeField] private RectTransform stackRoot;          // 접시 윗면 중앙이 원점
        [SerializeField] private Image stackItemTemplate;          // 비활성 템플릿
        [SerializeField] private RectTransform topBun;             // 완성 시 얹히는 윗번 (비활성)
        [Tooltip("위에서 내려다보는 시점이라 기본은 0. 비스듬한 시점으로 바꾸려면 칸마다 올라가는 높이를 준다")]
        [SerializeField] private float stackBaseOffset = 0f;
        [SerializeField] private float stackStep = 0f;

        [Header("드래그 앤 드롭")]
        [Tooltip("재료를 이 영역 안에 놓으면 접시로 들어간다. 중심 기준 원으로 판정하고, 영역 밖에 놓거나 우클릭하면 원래 자리로 돌아간다")]
        [SerializeField] private RectTransform dropZone;
        [SerializeField] private Image dropZoneImage;
        [SerializeField, Range(0f, 1f)] private float dropZoneIdleAlpha = 0.08f;
        [SerializeField, Range(0f, 1f)] private float dropZoneHoverAlpha = 0.3f;
        [Tooltip("끌고 다니는 재료의 크기 배율")]
        [SerializeField] private float dragScale = 1.1f;
        [SerializeField, Range(0f, 1f)] private float dragGhostAlpha = 0.92f;
        [Tooltip("끌던 재료가 원래 자리로 돌아가는 시간")]
        [SerializeField, Min(0.05f)] private float returnDuration = 0.2f;
        [Tooltip("영역에 놓은 재료가 접시 가운데로 빨려 들어가 자리 잡는 시간")]
        [SerializeField, Min(0.05f)] private float snapDuration = 0.3f;
        [Tooltip("자리 잡을 때 살짝 지나쳤다가 돌아오는 정도")]
        [SerializeField, Min(0f)] private float snapOvershoot = 1.4f;

        [Header("던져 넣기 연출 (클릭/숫자키로 넣을 때)")]
        [SerializeField] private float flyDuration = 0.38f;
        [Tooltip("경로가 위로 휘어지는 정도. 클수록 크게 포물선을 그린다")]
        [SerializeField] private float flyArcHeight = 110f;
        [Tooltip("공중에서 가장 커졌을 때의 크기 배율 (위로 던져 올린 느낌)")]
        [SerializeField] private float flyStartScale = 1.3f;
        [Tooltip("출발할 때 던지듯 회전하는 최대 각도 (도). 착지할 때는 0에 가깝게 맞춰진다")]
        [SerializeField, Min(0f)] private float flySpinDegrees = 160f;
        [Tooltip("쌓일 때 재료가 살짝 삐뚤게 놓이는 최대 각도 (도). 0이면 반듯하게")]
        [SerializeField, Min(0f)] private float randomTiltDegrees = 6f;

        [Header("착지 타격감")]
        [Tooltip("착지 순간 눌렸다가 튀어 오르는 정도 (0.12 = 12%)")]
        [SerializeField, Range(0f, 0.4f)] private float landSquash = 0.14f;
        [SerializeField, Min(0.01f)] private float landSquashDuration = 0.22f;
        [Tooltip("착지 때 접시/번/쌓인 재료가 흔들리는 세기 (픽셀)")]
        [SerializeField, Min(0f)] private float impactShake = 10f;
        [Tooltip("흔들림이 잦아드는 속도. 클수록 빨리 멈춘다")]
        [SerializeField, Min(1f)] private float shakeDecay = 18f;
        [SerializeField] private RectTransform[] shakeTargets;     // 접시, 바닥 번, 쌓는 영역
        [Tooltip("착지 때 재료 뒤로 퍼지는 빛 테두리")]
        [SerializeField, Range(0f, 1f)] private float haloAlpha = 0.55f;
        [SerializeField] private float haloScale = 1.45f;
        [SerializeField, Min(0.01f)] private float haloDuration = 0.25f;
        [SerializeField, Min(0f)] private float topBunShake = 16f;
        [SerializeField] private bool showTopBun = true;
        [SerializeField] private float topBunStartScale = 1.5f;
        [SerializeField] private float topBunDropDuration = 0.25f;
        [Tooltip("덮인 직후 눌렸다 돌아오는 연출 시간")]
        [SerializeField, Min(0.01f)] private float topBunSettleDuration = 0.15f;
        [SerializeField, Range(0f, 0.3f)] private float topBunSquash = 0.06f;

        [Header("주문서 (우측 레시피 목록)")]
        [SerializeField] private RectTransform recipeContainer;    // 아래가 첫 재료
        [SerializeField] private StackRecipeRow recipeRowTemplate; // 비활성 템플릿
        [SerializeField] private float recipeRowStep = 62f;

        [Header("시간 / 별")]
        [SerializeField] private Image timeBar;                    // Filled Horizontal
        [SerializeField] private StarPopView starPop;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<StackRecipeRow> rows = new List<StackRecipeRow>();
        private readonly List<UnityEngine.Events.UnityAction> clickHandlers = new List<UnityEngine.Events.UnityAction>();
        private int pendingFlights;
        private Vector2[] shakeBase;
        private float shakePower;
        private bool shaking;

        // 드래그 상태
        private int dragSlot = -1;
        private Image dragGhost;
        private bool dropConsumed;
        private Camera uiCamera;

        // 영역 안에 놓았을 때 (재료 번호, 놓은 위치 - 쌓는 영역 로컬 좌표). 받은 쪽이 Place로 쓰면 소비된 것으로 본다.
        public event Action<int, Vector2> SlotDropped;
        public event Action<int> SlotClicked;
        public bool IsDragging => dragSlot >= 0;
        public int SlotCount => slots.Length;
        public int PendingFlights => pendingFlights;
        public IngredientType TypeOf(int slotIndex) => slots[slotIndex].type;

        private void Awake()
        {
            WireInput();

            // 흔들림이 끝나면 되돌아갈 원래 위치
            shakeBase = new Vector2[shakeTargets.Length];
            for (int i = 0; i < shakeTargets.Length; i++) shakeBase[i] = shakeTargets[i].anchoredPosition;

            if (dropZoneImage != null) SetDropZoneAlpha(dropZoneIdleAlpha);
        }

        // 각 재료 버튼을 끌 수 있게 하고, 클릭/번호 표시는 설정에 따라 켠다. (프리팹을 고치지 않고 코드로 붙인다)
        public void WireInput()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                var button = slots[i].button;

                var draggable = button.GetComponent<StackIngredientDraggable>();
                if (draggable == null) draggable = button.gameObject.AddComponent<StackIngredientDraggable>();
                draggable.Init(this, index);

                if (allowClick && clickHandlers.Count <= i)
                {
                    UnityEngine.Events.UnityAction handler = () => SlotClicked?.Invoke(index);
                    clickHandlers.Add(handler);
                    button.onClick.AddListener(handler);
                }

                if (slots[i].keyLabel != null)
                {
                    slots[i].keyLabel.text = (i + 1).ToString();
                    slots[i].keyLabel.gameObject.SetActive(showKeyLabels);
                }
            }
        }

        private void Update()
        {
            // 끄는 도중 우클릭하면 드래그를 취소하고 재료가 원래 자리로 돌아간다
            if (dragSlot >= 0 && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
                CancelDrag();
        }

        private void OnDisable() => CancelDrag();

        // ---------------- 드래그 앤 드롭 ----------------

        private RectTransform Layer => (RectTransform)transform;

        private Camera UiCamera()
        {
            if (uiCamera == null)
            {
                var canvas = GetComponentInParent<Canvas>();
                if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) uiCamera = canvas.worldCamera;
            }
            return uiCamera;
        }

        // 놓은 위치가 드롭 영역(중심 기준 원) 안인지. screenPosition은 화면 좌표.
        public bool IsOverDropZone(Vector2 screenPosition)
        {
            if (dropZone == null) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(dropZone, screenPosition, UiCamera(), out Vector2 local);
            return local.magnitude <= dropZone.rect.width * 0.5f;
        }

        // 드래그 시작: 재료를 본뜬 반투명 복제본이 마우스를 따라다니고, 원래 아이콘은 흐려진다.
        public bool BeginDrag(int slot, Vector2 screenPosition)
        {
            if (dragSlot >= 0 || slot < 0 || slot >= slots.Length) return false;

            var s = slots[slot];
            if (!s.button.interactable || !s.button.gameObject.activeInHierarchy) return false;

            dragSlot = slot;
            dragGhost = Instantiate(stackItemTemplate, Layer);
            dragGhost.gameObject.SetActive(true);
            dragGhost.sprite = s.stackSprite;
            dragGhost.color = new Color(s.stackColor.r, s.stackColor.g, s.stackColor.b, dragGhostAlpha);
            dragGhost.raycastTarget = false;
            dragGhost.rectTransform.sizeDelta = s.stackSize;
            dragGhost.rectTransform.localScale = Vector3.one * dragScale;
            dragGhost.rectTransform.localRotation = Quaternion.identity;
            dragGhost.transform.SetAsLastSibling();   // 다른 UI 위에 보이도록
            MoveGhost(screenPosition);
            SetIconAlpha(slot, 0.3f);
            return true;
        }

        public void Drag(int slot, Vector2 screenPosition)
        {
            if (dragSlot != slot || dragGhost == null) return;

            MoveGhost(screenPosition);
            SetDropZoneAlpha(IsOverDropZone(screenPosition) ? dropZoneHoverAlpha : dropZoneIdleAlpha);
        }

        // 버튼에서 손을 뗐다: 영역 안이면 접시로 들어가고, 아니거나 거절되면 원래 자리로 돌아간다.
        public void EndDrag(int slot, Vector2 screenPosition)
        {
            if (dragSlot != slot || dragGhost == null) return;   // 우클릭으로 이미 취소된 드래그는 무시

            var ghost = dragGhost;
            bool over = IsOverDropZone(screenPosition);
            dragSlot = -1;
            dragGhost = null;
            SetDropZoneAlpha(dropZoneIdleAlpha);

            if (over)
            {
                Vector2 dropLocal = stackRoot.InverseTransformPoint(ghost.transform.position);
                dropConsumed = false;
                SlotDropped?.Invoke(slot, dropLocal);
                if (dropConsumed)
                {
                    SafeDestroy(ghost.gameObject);   // 같은 자리에서 진짜 재료가 이어받아 접시로 들어간다
                    SetIconAlpha(slot, 1f);
                    return;
                }
            }

            StartCoroutine(ReturnGhost(ghost, slot));
        }

        // 드래그 취소 (우클릭, 미니게임 종료 등)
        public void CancelDrag()
        {
            if (dragSlot < 0) return;

            int slot = dragSlot;
            var ghost = dragGhost;
            dragSlot = -1;
            dragGhost = null;
            if (dropZoneImage != null) SetDropZoneAlpha(dropZoneIdleAlpha);

            if (ghost == null) { SetIconAlpha(slot, 1f); return; }
            if (isActiveAndEnabled) StartCoroutine(ReturnGhost(ghost, slot));
            else { SafeDestroy(ghost.gameObject); SetIconAlpha(slot, 1f); }
        }

        private void MoveGhost(Vector2 screenPosition)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Layer, screenPosition, UiCamera(), out Vector2 local);
            dragGhost.rectTransform.anchoredPosition = local;
        }

        private void SetDropZoneAlpha(float alpha)
        {
            if (dropZoneImage == null) return;
            var c = dropZoneImage.color;
            c.a = alpha;
            dropZoneImage.color = c;
        }

        private void SetIconAlpha(int slot, float alpha)
        {
            var s = slots[slot];
            if (s.icon == null) return;
            var c = s.stackColor;
            c.a = alpha;
            s.icon.color = c;
        }

        // 복제본이 원래 버튼 위치로 쏙 돌아가며 작아지고, 도착하면 원래 아이콘이 다시 선명해진다.
        private IEnumerator ReturnGhost(Image ghost, int slot)
        {
            if (ghost != null)
            {
                var rect = ghost.rectTransform;
                Vector2 from = rect.anchoredPosition;
                Vector3 worldHome = slots[slot].button.transform.position;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    Layer, RectTransformUtility.WorldToScreenPoint(UiCamera(), worldHome), UiCamera(), out Vector2 home);
                float iconWidth = slots[slot].icon != null ? slots[slot].icon.rectTransform.rect.width : slots[slot].stackSize.x;
                float endScale = Mathf.Clamp(iconWidth / Mathf.Max(slots[slot].stackSize.x, 1f), 0.3f, 1f);
                float startScale = rect.localScale.x;

                yield return UiTween.Animate(returnDuration, t =>
                {
                    if (ghost == null) return;
                    float e = 1f - (1f - t) * (1f - t);
                    rect.anchoredPosition = Vector2.Lerp(from, home, e);
                    rect.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, e);
                    var c = ghost.color;
                    c.a = Mathf.Lerp(dragGhostAlpha, 0.5f, e);
                    ghost.color = c;
                });

                if (ghost != null) SafeDestroy(ghost.gameObject);
            }

            // 그 사이 같은 재료를 다시 끌기 시작했다면 건드리지 않는다
            if (dragSlot != slot) SetIconAlpha(slot, 1f);
        }

        // 가속이 붙었다가 목표를 살짝 지나쳐서 돌아오는 이징 (t: 0~1, 끝값은 정확히 1)
        public static float EaseOutBack(float t, float overshoot)
        {
            float c3 = overshoot + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + overshoot * u * u;
        }

        // 에디터 테스트에서도 안전하게 지우기 위한 헬퍼
        private static void SafeDestroy(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        // 여러 재료가 동시에 착지해도 겹쳐서 어긋나지 않도록, 흔들림은 한 곳에서 합쳐서 처리한다.
        private void LateUpdate()
        {
            if (shakePower > 0.05f)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * shakePower;
                for (int i = 0; i < shakeTargets.Length; i++) shakeTargets[i].anchoredPosition = shakeBase[i] + offset;
                shakePower *= Mathf.Exp(-shakeDecay * Time.deltaTime);
                shaking = true;
            }
            else if (shaking)
            {
                RestoreShake();
            }
        }

        private void RestoreShake()
        {
            for (int i = 0; i < shakeTargets.Length; i++) shakeTargets[i].anchoredPosition = shakeBase[i];
            shakePower = 0f;
            shaking = false;
        }

        private void Impact(float power) => shakePower = Mathf.Max(shakePower, power);

        private void OnDestroy()
        {
            for (int i = 0; i < slots.Length && i < clickHandlers.Count; i++)
                if (slots[i].button != null) slots[i].button.onClick.RemoveListener(clickHandlers[i]);
        }

        public void ResetAll()
        {
            CancelDrag();
            foreach (var go in spawned) if (go != null) SafeDestroy(go);
            spawned.Clear();
            foreach (var r in rows) if (r != null) Destroy(r.gameObject);
            rows.Clear();
            pendingFlights = 0;
            if (shakeBase != null) RestoreShake();

            stackItemTemplate.gameObject.SetActive(false);
            if (recipeRowTemplate != null) recipeRowTemplate.gameObject.SetActive(false);
            topBun.gameObject.SetActive(false);
            SetTimeRemaining(1f);
            starPop.Hide();
            SetInteractable(true);

            foreach (var s in slots)
            {
                s.button.gameObject.SetActive(true);   // 이전 판에서 숨긴 버튼 복구
                if (s.icon == null) continue;
                s.icon.sprite = s.stackSprite;
                s.icon.color = s.stackColor;
            }
        }

        public void SetInteractable(bool value)
        {
            if (!value) CancelDrag();   // 끝나는 순간 끌고 있던 재료는 원래 자리로 돌려보낸다
            foreach (var s in slots) s.button.interactable = value;
        }

        public int GetMaxUses(int slotIndex) => slots[slotIndex].maxUses;

        // 다 쓴 재료는 버튼을 화면에서 아예 숨긴다. (날아가는 재료는 숨기기 전에 버튼 위치를 이미 읽어간다)
        public void SetSlotExhausted(int slotIndex, bool exhausted)
        {
            slots[slotIndex].button.gameObject.SetActive(!exhausted);
        }

        public void ShowRecipe(IReadOnlyList<IngredientType> recipe)
        {
            if (recipeContainer == null || recipeRowTemplate == null) return;   // 주문서를 옆에 띄우는 구성에서는 목록을 쓰지 않는다
            for (int i = 0; i < recipe.Count; i++)
            {
                var slot = FindSlot(recipe[i]);
                var row = Instantiate(recipeRowTemplate, recipeContainer);
                row.gameObject.SetActive(true);
                row.Setup(slot != null ? slot.stackSprite : null, slot != null ? slot.stackColor : Color.gray);
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0f, i * recipeRowStep);
                rows.Add(row);
            }
        }

        public void SetTimeRemaining(float normalized) => timeBar.fillAmount = Mathf.Clamp01(normalized);

        // 버튼 위치에서 접시 위 stackIndex번째 칸으로 재료가 날아와 쌓인다. (클릭/숫자키 입력용)
        public void Place(int stackIndex, int slotIndex, bool matchesRecipe)
        {
            StartCoroutine(FlyRoutine(stackIndex, slots[slotIndex], matchesRecipe));
        }

        // 드롭 영역에 놓은 위치(dropLocal: 쌓는 영역 로컬 좌표)에서 접시 가운데로 빨려 들어가 자리 잡는다.
        public void Place(int stackIndex, int slotIndex, bool matchesRecipe, Vector2 dropLocal)
        {
            dropConsumed = true;
            StartCoroutine(SnapRoutine(stackIndex, slots[slotIndex], matchesRecipe, dropLocal));
        }

        // 접시에 재료를 놓지 않고 드롭만 받아들인다 (윗빵: 끌던 복제본을 지우고 PlayFinish가 덮는 연출을 맡는다).
        public void ConsumeDrop() => dropConsumed = true;

        // 시간 초과 등으로 못 쌓은 주문서 칸을 불일치로 표시한다.
        public void MarkMissing(int stackedCount)
        {
            for (int i = stackedCount; i < rows.Count; i++)
                rows[i].SetState(StackRecipeRow.RowState.Mismatch);
        }

        public IEnumerator WaitForFlights()
        {
            while (pendingFlights > 0) yield return null;
        }

        // 위에서 내려다본 시점이므로, 윗번은 큰 크기에서 줄어들며(떨어지며) 재료 위를 덮는다.
        public IEnumerator PlayFinish(int stackedCount)
        {
            if (!showTopBun) yield break;

            // 재료는 나중에 생성될수록 위에 그려지므로, 윗번을 맨 위로 올려야 실제로 덮인다.
            topBun.SetAsLastSibling();
            topBun.anchoredPosition = new Vector2(0f, StackY(stackedCount));
            topBun.localScale = Vector3.one * topBunStartScale;
            topBun.localRotation = Quaternion.identity;
            topBun.gameObject.SetActive(true);

            yield return UiTween.Animate(topBunDropDuration, t =>
            {
                float e = t * t;   // 가속하며 떨어짐
                topBun.localScale = Vector3.one * Mathf.Lerp(topBunStartScale, 1f, e);
            });

            // 덮인 순간 크게 흔들리고, 살짝 눌렸다가 돌아온다
            Impact(topBunShake);
            yield return UiTween.Animate(topBunSettleDuration, t =>
                topBun.localScale = Vector3.one * (1f - topBunSquash * Mathf.Sin(t * Mathf.PI)));
            topBun.localScale = Vector3.one;
        }

        public IEnumerator PlayStars(int stars) => starPop.Play(stars);

        // 연출 없이 최종 별 상태를 바로 보여준다 (연출 건너뛰기용)
        public void ShowStarsInstant(int stars) => starPop.ShowInstant(stars);

        private IEnumerator FlyRoutine(int stackIndex, IngredientSlot slot, bool matches)
        {
            pendingFlights++;

            var item = Instantiate(stackItemTemplate, stackRoot);
            item.gameObject.SetActive(true);
            item.sprite = slot.stackSprite;
            item.color = slot.stackColor;
            var rect = item.rectTransform;
            rect.sizeDelta = slot.stackSize;
            spawned.Add(item.gameObject);

            // 버튼 위치에서 출발해, 버튼 아이콘 크기에서 튀어나오는 것처럼 시작한다
            Vector2 start = stackRoot.InverseTransformPoint(slot.button.transform.position);
            Vector2 target = new Vector2(0f, StackY(stackIndex));
            float iconWidth = slot.icon != null ? slot.icon.rectTransform.rect.width : slot.stackSize.x;
            float launchScale = Mathf.Clamp(iconWidth / Mathf.Max(slot.stackSize.x, 1f), 0.3f, 1f);
            float tilt = randomTiltDegrees > 0f ? UnityEngine.Random.Range(-randomTiltDegrees, randomTiltDegrees) : 0f;
            float spin = flySpinDegrees * (UnityEngine.Random.value < 0.5f ? -1f : 1f);

            // 2차 베지어: 위로 휘어진 포물선
            Vector2 control = Vector2.Lerp(start, target, 0.4f) + Vector2.up * flyArcHeight;

            rect.anchoredPosition = start;
            rect.localScale = Vector3.one * launchScale;

            yield return UiTween.Animate(flyDuration, t =>
            {
                if (rect == null) return;

                // 처음엔 느긋하게 떠올랐다가 접시 쪽으로 갈수록 확 빨라진다 (스무스스텝 + 가속 혼합)
                float smooth = t * t * (3f - 2f * t);
                float u = 0.5f * smooth + 0.5f * Mathf.Pow(t, 2.2f);
                float inv = 1f - u;
                rect.anchoredPosition = inv * inv * start + 2f * inv * u * control + u * u * target;

                // 크기: 던져 올리며 커졌다가(공중), 내려꽂히며 원래 크기로 가속해서 줄어든다
                const float rise = 0.3f;
                float s = t < rise
                    ? Mathf.Lerp(launchScale, flyStartScale, 1f - (1f - t / rise) * (1f - t / rise))
                    : Mathf.Lerp(flyStartScale, 1f, Mathf.Pow((t - rise) / (1f - rise), 2f));
                rect.localScale = Vector3.one * s;

                // 던져진 회전이 착지할 때 놓일 각도로 풀린다
                rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(spin, tilt, u));
            });

            if (rect == null) { pendingFlights--; yield break; }

            yield return Land(rect, item, slot, stackIndex, matches);
            pendingFlights--;
        }

        // 드롭 영역에서 접시 가운데로 부드럽게 빨려 들어가, 살짝 지나쳤다가 자리를 잡는다.
        private IEnumerator SnapRoutine(int stackIndex, IngredientSlot slot, bool matches, Vector2 start)
        {
            pendingFlights++;

            var item = Instantiate(stackItemTemplate, stackRoot);
            item.gameObject.SetActive(true);
            item.sprite = slot.stackSprite;
            item.color = slot.stackColor;
            var rect = item.rectTransform;
            rect.sizeDelta = slot.stackSize;
            spawned.Add(item.gameObject);

            Vector2 target = new Vector2(0f, StackY(stackIndex));
            float tilt = randomTiltDegrees > 0f ? UnityEngine.Random.Range(-randomTiltDegrees, randomTiltDegrees) : 0f;
            rect.anchoredPosition = start;
            rect.localScale = Vector3.one * dragScale;
            rect.localRotation = Quaternion.identity;

            yield return UiTween.Animate(snapDuration, t =>
            {
                if (rect == null) return;
                float e = EaseOutBack(t, snapOvershoot);
                rect.anchoredPosition = Vector2.LerpUnclamped(start, target, e);
                // 끌던 크기에서 접시 위 원래 크기로 줄고, 놓일 각도로 살짝 돌아간다
                rect.localScale = Vector3.one * Mathf.Lerp(dragScale, 1f, t * t * (3f - 2f * t));
                rect.localRotation = Quaternion.Euler(0f, 0f, tilt * t);
            });

            if (rect == null) { pendingFlights--; yield break; }
            rect.anchoredPosition = target;

            yield return Land(rect, item, slot, stackIndex, matches);
            pendingFlights--;
        }

        // 착지: 흔들림 + 빛 테두리 + 눌렸다 튀는 연출, 주문서 칸 표시
        private IEnumerator Land(RectTransform rect, Image item, IngredientSlot slot, int stackIndex, bool matches)
        {
            Impact(impactShake);
            StartCoroutine(HaloRoutine(item, slot));
            if (stackIndex < rows.Count)
                rows[stackIndex].SetState(matches ? StackRecipeRow.RowState.Match : StackRecipeRow.RowState.Mismatch);

            yield return UiTween.Animate(landSquashDuration, t =>
            {
                if (rect == null) return;
                // 쿵 눌렸다가 → 살짝 튀어 오르고 → 제자리
                float s = t < 0.35f ? Mathf.Lerp(1f, 1f - landSquash, t / 0.35f)
                        : t < 0.7f ? Mathf.Lerp(1f - landSquash, 1f + landSquash * 0.5f, (t - 0.35f) / 0.35f)
                        : Mathf.Lerp(1f + landSquash * 0.5f, 1f, (t - 0.7f) / 0.3f);
                rect.localScale = Vector3.one * s;
            });
            if (rect != null) rect.localScale = Vector3.one;
        }

        // 착지한 재료 뒤에서 커지며 사라지는 테두리. 재료가 가려지지 않도록 재료 바로 아래에 둔다.
        private IEnumerator HaloRoutine(Image item, IngredientSlot slot)
        {
            if (item == null || haloAlpha <= 0f) yield break;

            var halo = Instantiate(stackItemTemplate, stackRoot);
            halo.gameObject.SetActive(true);
            halo.sprite = slot.stackSprite;
            halo.raycastTarget = false;
            var rect = halo.rectTransform;
            rect.sizeDelta = slot.stackSize;
            rect.anchoredPosition = item.rectTransform.anchoredPosition;
            rect.localRotation = item.rectTransform.localRotation;
            halo.transform.SetSiblingIndex(item.transform.GetSiblingIndex());
            spawned.Add(halo.gameObject);

            yield return UiTween.Animate(haloDuration, t =>
            {
                if (halo == null) return;
                float e = 1f - (1f - t) * (1f - t);
                rect.localScale = Vector3.one * Mathf.Lerp(1f, haloScale, e);
                halo.color = new Color(1f, 1f, 1f, haloAlpha * (1f - t));
            });
            if (halo != null) Destroy(halo.gameObject);
        }

        private float StackY(int index) => stackBaseOffset + stackStep * (index + 0.5f);

        private IngredientSlot FindSlot(IngredientType type)
        {
            foreach (var s in slots) if (s.type == type) return s;
            return null;
        }
    }
}
