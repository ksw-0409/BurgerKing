using System.Collections;
using BurgerCoop.Core;
using BurgerCoop.MiniGames;
using BurgerCoop.Network;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 제한 시간이 끝나면 "영업 종료" 글자를 띄운 뒤 결과창을 보여준다.
    // 위쪽: 총 번 금액, 만든 버거 수, 버거 등급별 개수, 가게 등급. 아래쪽: 서빙한 버거 카드를 1열로 깐다.
    // 화면은 코드로 만든다. Canvas 아래의 빈 오브젝트에 붙이며, 다른 UI(미니게임, 계산서)보다 위에 그려진다.
    public class MatchResultScreen : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;

        private const int SortingOrder = 500;            // 미니게임과 계산서 화면보다 위
        private const float ReferenceWidth = 1920f;      // CanvasScaler 기준 해상도
        private const int MaxStarsPerBurger = 9;         // 번 + 패티 + 쌓기, 각 3개
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.96f);   // 리니어 색 공간이라 알파가 0.9 아래면 주방이 밝게 비친다
        private static readonly Color PanelColor = new Color(0.2f, 0.14f, 0.1f, 1f);
        private static readonly Color LightText = new Color(0.98f, 0.95f, 0.84f, 1f);
        private static readonly Color ButtonColor = new Color(0.85f, 0.35f, 0.2f, 1f);

        [Header("영업 종료 글자")]
        [SerializeField] private string closedText = "영업 종료!";
        [SerializeField, Min(0f)] private float bannerHold = 1.4f;
        [SerializeField, Min(0.05f)] private float bannerPop = 0.3f;

        [Header("버거 카드")]
        [Tooltip("10장까지는 겹치지 않고 1열로 들어가는 크기")]
        [SerializeField] private Vector2 cardSize = new Vector2(170f, 270f);
        [Tooltip("카드 사이 여백. 카드가 많아 화면을 넘으면 겹쳐서 깐다")]
        [SerializeField, Min(0f)] private float cardGap = 10f;
        [Tooltip("양옆 화면 여백")]
        [SerializeField, Min(0f)] private float sideMargin = 60f;
        [Tooltip("카드 아래쪽 가장자리의 화면 아래로부터 높이")]
        [SerializeField] private float cardBottom = 60f;
        [Tooltip("다음 카드가 날아오기까지의 간격")]
        [SerializeField, Min(0f)] private float dealInterval = 0.07f;
        [SerializeField, Min(1f)] private float hoverScale = 1.15f;
        [SerializeField] private float hoverLift = 40f;
        [SerializeField, Min(1f)] private float cardFollowSpeed = 14f;

        [Header("도장 - 카드 등급 (탁)")]
        [Tooltip("카드가 나온 뒤 등급이 찍히기까지. 카드가 자리에 거의 닿는 시간")]
        [SerializeField, Min(0f)] private float cardStampDelay = 0.2f;
        [SerializeField, Min(1f)] private float cardStampFromScale = 2f;
        [SerializeField, Min(0.01f)] private float cardStampDuration = 0.12f;
        [Tooltip("카드마다 -이 값 ~ +이 값 사이로 비스듬히 박힌다")]
        [SerializeField, Min(0f)] private float cardStampMaxTilt = 6f;

        [Header("도장 - 가게 등급 (쾅)")]
        [Tooltip("도장 테두리 그림 (Art/UI/ui_stamp_ring)")]
        [SerializeField] private Sprite stampRingSprite;
        [Tooltip("마지막 카드가 나온 뒤 쾅 찍기까지 기다리는 시간")]
        [SerializeField, Min(0f)] private float shopStampWait = 0.5f;
        [SerializeField, Min(1f)] private float shopStampFromScale = 3f;
        [SerializeField] private float shopStampFromTilt = -25f;
        [Tooltip("박힌 뒤 남는 기울기")]
        [SerializeField] private float shopStampTilt = -8f;
        [SerializeField, Min(0.01f)] private float shopStampDuration = 0.14f;
        [SerializeField, Min(0f)] private float shopSquashDuration = 0.12f;
        [SerializeField, Min(1f)] private float inkBurstScale = 1.7f;
        [SerializeField, Min(0.01f)] private float inkBurstDuration = 0.35f;
        [SerializeField, Min(0f)] private float shakeAmplitude = 14f;
        [SerializeField, Min(0.01f)] private float shakeDuration = 0.25f;

        // "가게 등급" 글자 아래에 들어가는 크기와 자리 (요약판 오른쪽 위 기준)
        private const float ShopStampSize = 240f;
        private const int ShopStampFontSize = 180;
        private static readonly Vector2 ShopStampPosition = new Vector2(-220f, -262f);

        private Font font;
        private RectTransform root;      // 어두운 배경 (흔들리지 않는다)
        private RectTransform content;   // 요약판, 버튼, 카드. 쾅 찍힐 때 통째로 흔들린다
        private RectTransform shopStamp; // 테두리 + 가게 등급 글자. 마지막에 찍힐 때까지 숨겨 둔다
        private Image shopStampRing;

        private void Start()
        {
            if (Game == null) return;
            Game.MatchEnded += Show;
        }

        private void OnDestroy()
        {
            if (Game != null) Game.MatchEnded -= Show;
        }

        private void Show(MatchResult result)
        {
            if (root != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32);
            BuildRoot();
            StartCoroutine(Play(result));
        }

        private IEnumerator Play(MatchResult result)
        {
            yield return ShowBanner();
            BuildSummary(result);
            BuildMenuButton();
            yield return DealCards(result);
            yield return WaitUnscaled(cardStampDelay + cardStampDuration + shopStampWait);
            yield return StampShopGrade();
        }

        // 화면 전체를 덮는 어두운 배경. 뒤쪽 주방을 누를 수 없게 마우스도 막는다.
        private void BuildRoot()
        {
            var go = new GameObject("MatchResult", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            go.transform.SetParent(transform, false);
            root = (RectTransform)go.transform;
            Stretch(root);

            var canvas = go.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
            go.GetComponent<Image>().color = DimColor;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(root, false);
            content = (RectTransform)contentGo.transform;
            Stretch(content);
        }

        private IEnumerator ShowBanner()
        {
            Text banner = AddText(content, "Banner", closedText, 140, LightText, FontStyle.Bold,
                                  new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 220f));
            var r = banner.rectTransform;

            yield return UiTween.Animate(bannerPop, t =>
                r.localScale = Vector3.one * StackAssemblyView.EaseOutBack(t, 1.4f));
            yield return WaitUnscaled(bannerHold);
            yield return UiTween.Animate(bannerPop, t =>
            {
                r.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 200f, t));
                banner.color = new Color(LightText.r, LightText.g, LightText.b, 1f - t);
            });
            Destroy(banner.gameObject);
        }

        // 위쪽 요약판: 왼쪽에 숫자, 오른쪽에 가게 등급
        private void BuildSummary(MatchResult result)
        {
            var panel = AddImage(content, "Summary", PanelColor);
            var r = panel.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -40f);
            r.sizeDelta = new Vector2(1300f, 400f);

            AddText(r, "Title", "오늘의 영업 결과", 52, LightText, FontStyle.Bold,
                    new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1200f, 70f));

            var left = new Vector2(0f, 1f);
            AddText(r, "Money", $"총 번 금액   {result.Money}G", 46, LightText, FontStyle.Bold,
                    left, new Vector2(420f, -130f), new Vector2(720f, 64f), TextAnchor.MiddleLeft);
            AddText(r, "Burgers", $"만든 버거   {result.BurgerCount}개", 46, LightText, FontStyle.Bold,
                    left, new Vector2(420f, -200f), new Vector2(720f, 64f), TextAnchor.MiddleLeft);
            BuildGradeCounts(r, result);

            // 가게 등급
            AddText(r, "ShopGradeLabel", "가게 등급", 36, LightText, FontStyle.Bold,
                    new Vector2(1f, 1f), new Vector2(-220f, -90f), new Vector2(360f, 50f));
            BuildShopStamp(r, result.ShopGrade);
        }

        // 등급색 도장 테두리 안에 가게 등급 글자. 찍히기 전까지 꺼 둔다.
        private void BuildShopStamp(RectTransform parent, BurgerGrade grade)
        {
            Color color = ResultCardView.GradeColor(grade);
            var go = new GameObject("ShopStamp", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            shopStamp = (RectTransform)go.transform;
            shopStamp.anchorMin = shopStamp.anchorMax = new Vector2(1f, 1f);
            shopStamp.pivot = new Vector2(0.5f, 0.5f);
            shopStamp.anchoredPosition = ShopStampPosition;
            shopStamp.sizeDelta = new Vector2(ShopStampSize, ShopStampSize);

            shopStampRing = AddImage(shopStamp, "Ring", color);
            shopStampRing.sprite = stampRingSprite;
            shopStampRing.enabled = stampRingSprite != null;   // 그림이 없으면 글자만 찍는다
            Stretch(shopStampRing.rectTransform);

            AddText(shopStamp, "Grade", grade.ToString(), ShopStampFontSize, color, FontStyle.Bold,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(ShopStampSize, ShopStampSize));
            go.SetActive(false);
        }

        // 쾅: 크게 떨어져 박히는 순간 잉크가 퍼지고 결과창이 흔들린 뒤, 도장이 살짝 눌렸다 돌아온다.
        private IEnumerator StampShopGrade()
        {
            var group = shopStamp.GetComponent<CanvasGroup>();
            yield return StampEffect.Slam(shopStamp, StampEffect.AlphaOf(group), shopStampFromScale,
                                          shopStampFromTilt, shopStampTilt, shopStampDuration);

            if (shopStampRing.enabled) StartCoroutine(InkBurst());
            StartCoroutine(StampEffect.Shake(content, shakeAmplitude, shakeDuration));
            yield return StampEffect.Squash(shopStamp, shopSquashDuration);
        }

        // 박힌 도장 테두리를 복사해 퍼뜨린다
        private IEnumerator InkBurst()
        {
            var ring = Instantiate(shopStampRing, shopStamp.parent);
            var r = ring.rectTransform;
            r.anchorMin = r.anchorMax = shopStamp.anchorMin;
            r.pivot = shopStamp.pivot;
            r.anchoredPosition = shopStamp.anchoredPosition;
            r.sizeDelta = shopStamp.sizeDelta;
            r.localRotation = shopStamp.localRotation;
            r.SetSiblingIndex(shopStamp.GetSiblingIndex());   // 도장 뒤에서 퍼진다
            yield return StampEffect.InkBurst(r, ring, inkBurstScale, inkBurstDuration);
        }

        // S 3   A 4   B 2 ... 등급 글자는 등급색, 개수는 밝은 글자
        private void BuildGradeCounts(RectTransform parent, MatchResult result)
        {
            const float startX = 60f;
            const float step = 150f;
            int column = 0;
            for (int g = (int)BurgerGrade.S; g >= (int)BurgerGrade.D; g--, column++)
            {
                var grade = (BurgerGrade)g;
                float x = startX + step * column;
                AddText(parent, $"Grade{grade}", grade.ToString(), 52, ResultCardView.GradeColor(grade), FontStyle.Bold,
                        new Vector2(0f, 1f), new Vector2(x + 25f, -290f), new Vector2(50f, 70f));
                AddText(parent, $"Count{grade}", $"x{result.CountOf(grade)}", 40, LightText, FontStyle.Normal,
                        new Vector2(0f, 1f), new Vector2(x + 85f, -290f), new Vector2(80f, 70f), TextAnchor.MiddleLeft);
            }
        }

        private void BuildMenuButton()
        {
            var image = AddImage(content, "MenuButton", ButtonColor);
            image.raycastTarget = true;
            var r = image.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
            // 요약판 바로 아래. 마우스를 올려 커진 카드와도 겹치지 않는 높이다
            r.anchoredPosition = new Vector2(0f, -470f);
            r.sizeDelta = new Vector2(360f, 80f);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(GoToMainMenu);
            AddText(r, "Label", "메인 화면으로", 36, LightText, FontStyle.Bold,
                    new Vector2(0.5f, 0.5f), Vector2.zero, r.sizeDelta);
        }

        private IEnumerator DealCards(MatchResult result)
        {
            int count = result.BurgerCount;
            if (count == 0)
            {
                AddText(content, "NoBurgers", "서빙한 버거가 없습니다", 40, LightText, FontStyle.Normal,
                        new Vector2(0.5f, 0f), new Vector2(0f, cardBottom + cardSize.y * 0.5f), new Vector2(900f, 60f));
                yield break;
            }

            // 카드 중심 사이 거리. 화면 안에 다 들어가지 않으면 줄여서 카드끼리 겹친다.
            float usable = ReferenceWidth - sideMargin * 2f - cardSize.x;
            float spacing = count > 1 ? Mathf.Min(cardSize.x + cardGap, usable / (count - 1)) : 0f;
            float firstX = -spacing * (count - 1) * 0.5f;
            var start = new Vector2(0f, -cardSize.y - 200f);   // 화면 아래 밖에서 날아온다

            for (int i = 0; i < count; i++)
            {
                var card = ResultCardView.Create(content, font, result.Served[i], MaxStarsPerBurger,
                                                 cardSize, hoverScale, hoverLift, cardFollowSpeed);
                var home = new Vector2(firstX + spacing * i, cardBottom);
                card.SetHome(home, content.childCount - 1, new Vector2(home.x, start.y));
                card.StampGrade(cardStampDelay, cardStampFromScale, CardTilt(i), cardStampDuration);
                yield return WaitUnscaled(dealInterval);
            }
        }

        // 카드마다 다르지만 매번 같은 기울기 (-max ~ +max). 번호를 흩어 이웃 카드끼리 방향이 섞이게 한다
        private float CardTilt(int index)
        {
            const int spread = 7;   // 7칸으로 나눈 기울기 중 하나
            int slot = (index * 3) % spread;   // 3은 7과 서로소라 0~6이 골고루 나온다
            return Mathf.Lerp(-cardStampMaxTilt, cardStampMaxTilt, slot / (float)(spread - 1));
        }

        private void GoToMainMenu()
        {
            if (NetworkSession.Instance != null) NetworkSession.Instance.Close();
            SceneManager.LoadScene(NetworkSession.MenuSceneName);
        }

        private static IEnumerator WaitUnscaled(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static Image AddImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text AddText(Transform parent, string name, string value, int fontSize, Color color, FontStyle style,
                             Vector2 anchor, Vector2 position, Vector2 size, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = position;
            r.sizeDelta = size;

            var text = go.GetComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
