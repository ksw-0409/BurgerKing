using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // 로직 값을 UI에 반영만 한다. 모든 요소는 Image(스프라이트 슬롯)라 도트 아트로 교체해도 코드 수정이 없다.
    // 화면: 도마 위에 통짜 채소가 놓여 있고, 칼질할 때마다 채소가 더 많은 작은 조각으로 쪼개지며 퍼진다.
    // 조각은 각 채소의 통짜 Image를 복제해서 만들므로, 스프라이트를 바꾸면 조각도 같은 스프라이트가 된다.
    // 채소/칼/조각은 모두 도마(board)의 자식이며 도마 로컬 좌표를 쓴다.
    public class PrepChopView : MonoBehaviour
    {
        [Serializable]
        public class Veggie
        {
            public IngredientType type = IngredientType.Lettuce;
            [Tooltip("다지기 전 통짜 모습. 조각 템플릿으로도 쓴다 (도마의 자식)")] public Image whole;
            public Vector2 wholeSize = new Vector2(200f, 200f);
            [Tooltip("다 다져졌을 때 조각이 퍼지는 반경 (픽셀)")]
            [Min(0f)] public float spreadRadius = 90f;
        }

        [Header("도마 / 채소")]
        [SerializeField] private RectTransform board;
        [SerializeField] private Veggie[] veggies;
        [Tooltip("다 다졌을 때 채소 하나가 쪼개지는 조각 수")]
        [SerializeField, Min(1)] private int maxPieces = 14;
        [Tooltip("조각 하나의 최소 크기 (통짜 대비 배율)")]
        [SerializeField, Range(0.05f, 1f)] private float minPieceScale = 0.18f;
        [Tooltip("조각마다 크기가 들쭉날쭉한 정도")]
        [SerializeField, Range(0f, 0.5f)] private float pieceSizeJitter = 0.25f;
        [SerializeField, Range(0f, 0.3f)] private float pieceShadeJitter = 0.12f;

        [Header("칼 (pivot = 칼날 아래 중앙)")]
        [SerializeField] private RectTransform knife;
        [Tooltip("내려찍기 전 칼날이 채소 중심보다 이만큼 위에 있다")]
        [SerializeField] private float knifeLift = 170f;
        [Tooltip("내려찍었을 때 칼날 위치 (채소 중심 기준)")]
        [SerializeField] private float knifeHitOffset = -20f;
        [SerializeField, Min(0.02f)] private float knifeDownDuration = 0.035f;
        [SerializeField, Min(0.02f)] private float knifeUpDuration = 0.08f;

        [Header("타격감")]
        [SerializeField, Min(0f)] private float impactShake = 9f;
        [SerializeField, Min(1f)] private float shakeDecay = 20f;
        [Tooltip("칼에 맞은 채소가 납작하게 눌리는 정도")]
        [SerializeField, Range(0f, 0.4f)] private float hitSquash = 0.18f;
        [SerializeField, Min(0.02f)] private float hitSquashDuration = 0.12f;
        [Tooltip("칼질마다 튀는 부스러기 수")]
        [SerializeField, Min(0)] private int chipsPerChop = 2;
        [SerializeField, Min(0.05f)] private float chipDuration = 0.3f;
        [SerializeField] private float chipDistance = 90f;
        [SerializeField] private float chipSize = 26f;

        [Header("게이지 / 안내")]
        [SerializeField] private Image progressBar;                // Filled Horizontal
        [SerializeField] private Text countText;
        [SerializeField] private Text hintText;
        [SerializeField, Min(0f)] private float hintBlinkSpeed = 5f;

        [Header("완료 연출")]
        [SerializeField] private float finishBounce = 0.18f;
        [SerializeField, Min(0.05f)] private float finishDuration = 0.3f;

        private List<Image>[] pieces;
        private Vector2[] centers;
        private Vector2[][] offsets;     // 단위 원 안의 위치
        private float[][] sizes;         // 조각별 크기 배율 (지터)
        private float[][] angles;
        private int[] visibleCounts;
        private Color[][] shades;

        private Vector2 boardBase;
        private float shakePower;
        private bool shaking;
        private Coroutine chopRoutine;
        private readonly List<GameObject> chips = new List<GameObject>();

        public void Setup()
        {
            if (pieces == null) BuildPieces();

            foreach (var c in chips) if (c != null) Destroy(c);
            chips.Clear();

            boardBase = board.anchoredPosition;
            shakePower = 0f;
            shaking = false;

            for (int v = 0; v < veggies.Length; v++)
                foreach (var p in pieces[v]) p.rectTransform.localScale = Vector3.one;

            if (veggies.Length > 0) knife.anchoredPosition = centers[0] + Vector2.up * knifeLift;
            knife.SetAsLastSibling();
            if (hintText != null) hintText.gameObject.SetActive(true);
        }

        // 통짜 채소 Image를 복제해 조각 풀을 만든다. 조각 배치는 채소 번호를 시드로 고정해 매번 같은 모양이다.
        private void BuildPieces()
        {
            int n = veggies.Length;
            pieces = new List<Image>[n];
            centers = new Vector2[n];
            offsets = new Vector2[n][];
            sizes = new float[n][];
            angles = new float[n][];
            shades = new Color[n][];
            visibleCounts = new int[n];

            for (int v = 0; v < n; v++)
            {
                var veg = veggies[v];
                var random = new System.Random(1000 + v * 37);
                centers[v] = veg.whole.rectTransform.anchoredPosition;
                pieces[v] = new List<Image> { veg.whole };
                offsets[v] = new Vector2[maxPieces];
                sizes[v] = new float[maxPieces];
                angles[v] = new float[maxPieces];
                shades[v] = new Color[maxPieces];

                Color baseColor = IngredientVisuals.ColorOf(veg.type);
                for (int k = 0; k < maxPieces; k++)
                {
                    if (k > 0)
                    {
                        var copy = Instantiate(veg.whole, veg.whole.transform.parent);
                        copy.name = $"{veg.whole.name}_Piece{k}";
                        copy.raycastTarget = false;
                        pieces[v].Add(copy);
                    }

                    // 원 안에 고르게 퍼지도록 반지름은 sqrt 분포
                    double a = random.NextDouble() * Math.PI * 2.0;
                    float r = (float)Math.Sqrt(random.NextDouble());
                    offsets[v][k] = new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * r;
                    sizes[v][k] = 1f + ((float)random.NextDouble() * 2f - 1f) * pieceSizeJitter;
                    angles[v][k] = (float)random.NextDouble() * 360f;
                    float shade = 1f - (float)random.NextDouble() * pieceShadeJitter;
                    shades[v][k] = new Color(baseColor.r * shade, baseColor.g * shade, baseColor.b * shade, baseColor.a);
                }
                veg.whole.raycastTarget = false;
            }
        }

        // 진행도(0~1)에 따라 채소마다 조각 수를 늘리고, 조각은 작아지며 넓게 퍼진다. 0 = 통짜, 1 = 잘게 다짐.
        public void SetChop(float progress01, int servingsDone, int totalServings)
        {
            float p = Mathf.Clamp01(progress01);
            int count = 1 + Mathf.RoundToInt(p * (maxPieces - 1));
            float spread01 = maxPieces > 1 ? Mathf.Sqrt((count - 1f) / (maxPieces - 1f)) : 0f;
            float scale = Mathf.Max(minPieceScale, 1f / Mathf.Sqrt(count));

            for (int v = 0; v < veggies.Length; v++)
            {
                var veg = veggies[v];
                visibleCounts[v] = count;
                for (int k = 0; k < pieces[v].Count; k++)
                {
                    var piece = pieces[v][k];
                    bool on = k < count;
                    piece.gameObject.SetActive(on);
                    if (!on) continue;

                    var rect = piece.rectTransform;
                    bool whole = count == 1;
                    rect.anchoredPosition = centers[v] + (whole ? Vector2.zero : offsets[v][k] * veg.spreadRadius * spread01);
                    rect.sizeDelta = veg.wholeSize * (whole ? 1f : scale * sizes[v][k]);
                    rect.localRotation = Quaternion.Euler(0f, 0f, whole ? 0f : angles[v][k]);
                    piece.color = whole ? IngredientVisuals.ColorOf(veg.type) : shades[v][k];
                }
            }

            if (progressBar != null) progressBar.fillAmount = p;
            if (countText != null) countText.text = $"{servingsDone} / {totalServings}";
        }

        // 칼질 한 번: 칼이 채소를 번갈아 가며 쾅 내려찍고, 맞은 채소가 눌리고 부스러기가 튄다.
        // 연타로 이전 칼질이 덜 끝났으면 끊고 새로 찍는다.
        public void PlayChop(int pressIndex)
        {
            if (veggies.Length == 0) return;
            int v = (pressIndex - 1) % veggies.Length;
            if (chopRoutine != null) StopCoroutine(chopRoutine);
            chopRoutine = StartCoroutine(ChopRoutine(v));
        }

        private IEnumerator ChopRoutine(int v)
        {
            Vector2 up = centers[v] + Vector2.up * knifeLift;
            Vector2 hit = centers[v] + Vector2.up * knifeHitOffset;
            Vector2 from = new Vector2(centers[v].x, knife.anchoredPosition.y);   // 옆 채소로 바로 옮겨서 찍는다

            yield return UiTween.Animate(knifeDownDuration, t =>
                knife.anchoredPosition = Vector2.Lerp(from, hit, t * t));

            shakePower = Mathf.Max(shakePower, impactShake);
            StartCoroutine(SquashRoutine(v));
            for (int i = 0; i < chipsPerChop; i++) StartCoroutine(ChipRoutine(v));

            yield return UiTween.Animate(knifeUpDuration, t =>
                knife.anchoredPosition = Vector2.Lerp(hit, up, 1f - (1f - t) * (1f - t)));
            chopRoutine = null;
        }

        private IEnumerator SquashRoutine(int v)
        {
            var list = pieces[v];
            yield return UiTween.Animate(hitSquashDuration, t =>
            {
                float s = hitSquash * Mathf.Sin(t * Mathf.PI);
                var scale = new Vector3(1f + s * 0.6f, 1f - s, 1f);
                for (int k = 0; k < visibleCounts[v]; k++) list[k].rectTransform.localScale = scale;
            });
        }

        // 맞은 자리에서 작은 조각이 포물선으로 튀었다가 사라진다
        private IEnumerator ChipRoutine(int v)
        {
            var chip = Instantiate(veggies[v].whole, veggies[v].whole.transform.parent);
            chip.gameObject.SetActive(true);
            chip.name = "Chip";
            chips.Add(chip.gameObject);
            var rect = chip.rectTransform;
            rect.sizeDelta = Vector2.one * chipSize * UnityEngine.Random.Range(0.7f, 1.2f);
            Color c = IngredientVisuals.ColorOf(veggies[v].type);
            chip.color = c;

            Vector2 start = centers[v];
            float dir = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Vector2 end = start + new Vector2(dir * chipDistance * UnityEngine.Random.Range(0.6f, 1.2f),
                                              -UnityEngine.Random.Range(10f, 40f));
            float height = chipDistance * UnityEngine.Random.Range(0.5f, 0.9f);
            float spin = UnityEngine.Random.Range(-540f, 540f);

            yield return UiTween.Animate(chipDuration, t =>
            {
                if (rect == null) return;
                rect.anchoredPosition = Vector2.Lerp(start, end, t) + Vector2.up * (4f * height * t * (1f - t));
                rect.localRotation = Quaternion.Euler(0f, 0f, spin * t);
                chip.color = new Color(c.r, c.g, c.b, 1f - t * t);
            });

            chips.Remove(chip.gameObject);
            if (chip != null) Destroy(chip.gameObject);
        }

        public IEnumerator PlayFinish()
        {
            if (hintText != null) hintText.gameObject.SetActive(false);
            shakePower = Mathf.Max(shakePower, impactShake * 1.5f);

            yield return UiTween.Animate(finishDuration, t =>
            {
                float s = 1f + finishBounce * Mathf.Sin(t * Mathf.PI);
                for (int v = 0; v < veggies.Length; v++)
                    for (int k = 0; k < visibleCounts[v]; k++)
                        pieces[v][k].rectTransform.localScale = Vector3.one * s;
            });
        }

        private void Update()
        {
            if (hintText == null || !hintText.gameObject.activeSelf) return;
            var c = hintText.color;
            c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * hintBlinkSpeed));
            hintText.color = c;
        }

        // 연타로 흔들림이 겹쳐도 어긋나지 않도록 도마 위치는 한 곳에서 처리한다
        private void LateUpdate()
        {
            if (shakePower > 0.05f)
            {
                board.anchoredPosition = boardBase + UnityEngine.Random.insideUnitCircle * shakePower;
                shakePower *= Mathf.Exp(-shakeDecay * Time.deltaTime);
                shaking = true;
            }
            else if (shaking)
            {
                board.anchoredPosition = boardBase;
                shakePower = 0f;
                shaking = false;
            }
        }
    }
}
