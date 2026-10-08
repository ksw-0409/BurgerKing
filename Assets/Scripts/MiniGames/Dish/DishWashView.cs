using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // 로직 값을 UI에 반영만 한다. 모든 요소는 Image(스프라이트 슬롯)라 도트 아트로 교체해도 코드 수정이 없다.
    // 화면: 설거지통 하나에 접시가 흩어져 있고, 접시마다 얼룩이 붙어 있다. 그 접시 근처를 문질러야 해당 접시의 얼룩이 지워진다.
    public class DishWashView : MonoBehaviour
    {
        [Header("설거지통. 접시/스펀지/거품의 좌표 기준 (마우스는 통 밖으로도 자유롭게 움직인다)")]
        [SerializeField] private RectTransform scrubArea;

        [Header("접시 (앞 번호부터 사용)")]
        [SerializeField] private RectTransform[] plates;
        [Tooltip("접시마다 붙은 얼룩. 접시 i의 k번째 얼룩 = stains[i * stainsPerPlate + k]")]
        [SerializeField] private Image[] stains;
        [SerializeField, Min(1)] private int stainsPerPlate = 3;
        [Tooltip("접시 가장자리에서 이만큼 바깥까지도 '접시 근처'로 본다 (픽셀)")]
        [SerializeField, Min(0f)] private float reachPadding = 30f;
        [Tooltip("문지르는 중인 접시를 비추는 색")]
        [SerializeField] private Color highlightColor = new Color(1f, 0.97f, 0.75f, 1f);
        [SerializeField, Range(0f, 1f)] private float highlightAmount = 0.6f;
        [Tooltip("깨끗해진 접시가 사라지기 전에 한 번 튀어 오르는 정도와 시간")]
        [SerializeField] private float cleanPopScale = 1.12f;
        [SerializeField] private float cleanPopDuration = 0.2f;

        [Header("스펀지 / 거품")]
        [SerializeField] private RectTransform sponge;
        [SerializeField] private Vector2 spongeRestPosition = new Vector2(580f, -290f);
        [SerializeField] private float spongeFollowSharpness = 25f;
        [SerializeField] private Image bubbleTemplate;             // 비활성 템플릿
        [SerializeField] private int maxBubbles = 40;

        [Header("청결도 바 / 남은 접시 수")]
        [SerializeField] private Image progressBar;                // Filled Horizontal
        [SerializeField] private Text countText;

        [Header("완료 연출")]
        [Tooltip("마지막 접시가 사라진 뒤 완료 이벤트를 내기 전의 짧은 여운 (초)")]
        [SerializeField, Min(0f)] private float finishDelay = 0.25f;

        private int visibleCount;
        private int bubbleCount;
        private int highlightedSlot = -1;
        private Image[] plateImages;
        private Color[] plateBaseColors;

        public RectTransform ScrubArea => scrubArea;
        public int Capacity => plates.Length;
        public int VisibleCount => visibleCount;

        // 접시 중심 위치와 '근처'로 인정하는 반경 (설거지통 로컬 좌표)
        public Vector2 PlatePosition(int slot) => plates[slot].anchoredPosition;
        public float PlateReach(int slot) => plates[slot].sizeDelta.x * 0.5f + reachPadding;

        // 시작/이어 닦기 때 화면을 맞춘다. 접시 상태는 이어서 SetSlotClean으로 채운다.
        public void Setup(int slotCount)
        {
            visibleCount = Mathf.Clamp(slotCount, 0, plates.Length);

            if (plateImages == null)
            {
                plateImages = new Image[plates.Length];
                plateBaseColors = new Color[plates.Length];
                for (int i = 0; i < plates.Length; i++)
                {
                    plateImages[i] = plates[i].GetComponent<Image>();
                    plateBaseColors[i] = plateImages[i] != null ? plateImages[i].color : Color.white;
                }
            }

            for (int i = 0; i < plates.Length; i++)
            {
                plates[i].gameObject.SetActive(i < visibleCount);
                plates[i].localScale = Vector3.one;
                if (plateImages[i] != null) plateImages[i].color = plateBaseColors[i];
            }

            highlightedSlot = -1;
            sponge.anchoredPosition = spongeRestPosition;
            sponge.localRotation = Quaternion.identity;
            sponge.localScale = Vector3.one;
            bubbleTemplate.gameObject.SetActive(false);
        }

        // 접시 하나의 청결도(0~1)를 얼룩으로 표시한다. 얼룩이 하나씩 차례로 옅어지며 사라지고, 다 지워지면 깨끗한 접시다.
        public void SetSlotClean(int slot, float clean01)
        {
            if (slot < 0 || slot >= visibleCount) return;

            float dirt = 1f - Mathf.Clamp01(clean01);
            for (int k = 0; k < stainsPerPlate; k++)
            {
                var stain = stains[slot * stainsPerPlate + k];
                float a = StainAlpha(dirt, k, stainsPerPlate);
                var c = stain.color;
                c.a = a;
                stain.color = c;
                stain.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, a);
                stain.gameObject.SetActive(a > 0.01f);
            }
        }

        // 접시의 남은 때(1 = 아주 더러움, 0 = 깨끗)에서 k번째 얼룩의 투명도. 얼룩이 차례로 하나씩 사라진다.
        public static float StainAlpha(float plateDirt01, int stainIndex, int stainCount)
        {
            float clean = 1f - Mathf.Clamp01(plateDirt01);
            return 1f - Mathf.Clamp01(clean * stainCount - stainIndex);
        }

        public void SetOverall(float progress01, int remainingPlates)
        {
            progressBar.fillAmount = Mathf.Clamp01(progress01);
            if (countText != null) countText.text = remainingPlates.ToString();
        }

        // 지금 문지르고 있는 접시를 살짝 밝게 비춘다. -1이면 해제.
        public void SetActiveSlot(int slot)
        {
            if (slot == highlightedSlot) return;

            if (highlightedSlot >= 0 && highlightedSlot < visibleCount && plateImages[highlightedSlot] != null)
                plateImages[highlightedSlot].color = plateBaseColors[highlightedSlot];

            highlightedSlot = slot;
            if (slot >= 0 && slot < visibleCount && plateImages[slot] != null)
                plateImages[slot].color = Color.Lerp(plateBaseColors[slot], highlightColor, highlightAmount);
        }

        // 접시 하나가 깨끗해진 순간 살짝 튀어 오른 뒤, 화면에서 사라진다(비활성화).
        public void PopSlot(int slot)
        {
            if (slot < 0 || slot >= visibleCount) return;
            if (highlightedSlot == slot) SetActiveSlot(-1);
            StartCoroutine(PopAndHide(plates[slot]));
        }

        // 이어 닦기로 시작했을 때 이미 깨끗한 접시처럼, 연출 없이 바로 숨긴다.
        public void HideSlot(int slot)
        {
            if (slot < 0 || slot >= plates.Length) return;
            if (highlightedSlot == slot) SetActiveSlot(-1);
            plates[slot].gameObject.SetActive(false);
        }

        private IEnumerator PopAndHide(RectTransform target)
        {
            yield return UiTween.Animate(cleanPopDuration, t =>
            {
                if (target != null)
                    target.localScale = Vector3.one * (1f + (cleanPopScale - 1f) * Mathf.Sin(t * Mathf.PI));
            });

            if (target != null)
            {
                target.localScale = Vector3.one;
                target.gameObject.SetActive(false);
            }
        }

        // 스펀지는 마우스 위치를 따라간다. 설거지통 밖이어도 화면 어디서든 자유롭게 움직인다.
        // 문지르는 중에는 흔들린다. 마우스가 없으면 제자리로 돌아간다.
        public void UpdateSponge(Vector2 localPointer, bool hasPointer, bool scrubbing)
        {
            Vector2 target = hasPointer ? localPointer : spongeRestPosition;
            float k = 1f - Mathf.Exp(-spongeFollowSharpness * Time.deltaTime);
            sponge.anchoredPosition = Vector2.Lerp(sponge.anchoredPosition, target, k);

            float angle = scrubbing ? Mathf.Sin(Time.time * 40f) * 9f : 0f;
            sponge.localRotation = Quaternion.Lerp(sponge.localRotation, Quaternion.Euler(0f, 0f, angle), k);
            sponge.localScale = Vector3.Lerp(sponge.localScale, Vector3.one * (scrubbing ? 0.93f : 1f), k);
        }

        public void EmitBubbles(Vector2 localPosition, int count)
        {
            for (int i = 0; i < count && bubbleCount < maxBubbles; i++)
                StartCoroutine(BubbleRoutine(localPosition));
        }

        private IEnumerator BubbleRoutine(Vector2 origin)
        {
            bubbleCount++;
            var bubble = Instantiate(bubbleTemplate, scrubArea);
            bubble.gameObject.SetActive(true);
            bubble.raycastTarget = false;
            var rect = bubble.rectTransform;
            float size = Random.Range(14f, 32f);
            rect.sizeDelta = new Vector2(size, size);
            Vector2 start = origin + Random.insideUnitCircle * 30f;
            float drift = Random.Range(-35f, 35f);
            float rise = Random.Range(70f, 120f);
            float life = Random.Range(0.4f, 0.7f);

            yield return UiTween.Animate(life, t =>
            {
                if (bubble == null) return;
                rect.anchoredPosition = start + new Vector2(drift * t, rise * t);
                rect.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.2f, t);
                bubble.color = new Color(1f, 1f, 1f, 0.75f * (1f - t));
            });

            if (bubble != null) Destroy(bubble.gameObject);
            bubbleCount--;
        }

        // 모든 접시가 깨끗해져 사라진 뒤, 마지막 접시의 사라지는 연출이 끝날 시간을 주고 마무리한다.
        public IEnumerator PlayFinish()
        {
            SetActiveSlot(-1);
            SetOverall(1f, 0);
            yield return new WaitForSeconds(cleanPopDuration + finishDelay);
        }
    }
}
