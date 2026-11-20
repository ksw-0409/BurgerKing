using System.Collections;
using BurgerCoop.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 결과창 하단에 깔리는 서빙한 버거 카드 한 장. 마우스를 올리면 커지며 위로 떠오르고 맨 앞에 그려진다.
    // 위치는 매 프레임 목표 자리로 부드럽게 따라가므로, 처음에 화면 밖에 두기만 하면 날아와 깔리는 연출이 된다.
    public class ResultCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static readonly Color PaperColor = new Color(0.98f, 0.95f, 0.84f, 1f);   // 주문서와 같은 종이색
        private static readonly Color InkColor = new Color(0.2f, 0.14f, 0.1f, 1f);
        private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.45f);
        private const string StarOn = "★";
        private const string StarOff = "☆";
        private const float StripeHeight = 14f;   // 위쪽 등급색 띠

        private RectTransform rect;
        private Vector2 home;
        private int homeSibling;
        private bool hovered;
        private float hoverScale;
        private float hoverLift;
        private float followSpeed;
        private Text gradeText;   // 카드가 자리에 닿을 때 도장처럼 찍힌다. 그 전까지 숨겨 둔다

        public RectTransform Rect => rect;

        // 등급 글자 색. 결과창 위쪽의 등급별 개수와 가게 등급도 같은 색을 쓴다.
        public static Color GradeColor(BurgerGrade grade)
        {
            switch (grade)
            {
                case BurgerGrade.S: return new Color(1f, 0.74f, 0.1f);
                case BurgerGrade.A: return new Color(0.9f, 0.3f, 0.25f);
                case BurgerGrade.B: return new Color(0.25f, 0.55f, 0.9f);
                case BurgerGrade.C: return new Color(0.3f, 0.65f, 0.35f);
                default: return new Color(0.5f, 0.5f, 0.5f);
            }
        }

        public static ResultCardView Create(Transform parent, Font font, ServeResult served, int maxStars,
                                            Vector2 size, float hoverScale, float hoverLift, float followSpeed)
        {
            var go = new GameObject($"ResultCard #{served.OrderId}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var card = go.AddComponent<ResultCardView>();
            card.hoverScale = hoverScale;
            card.hoverLift = hoverLift;
            card.followSpeed = followSpeed;
            card.Build(font, served, maxStars, size);
            return card;
        }

        private void Build(Font font, ServeResult served, int maxStars, Vector2 size)
        {
            rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);   // 화면 아래 가운데 기준
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = size;

            var paper = GetComponent<Image>();
            paper.color = PaperColor;   // 마우스 판정은 종이 한 장으로 받는다
            var shadow = gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = new Vector2(6f, -6f);

            Color gradeColor = GradeColor(served.Grade);
            var stripe = AddImage("GradeStripe", gradeColor);
            StretchTop(stripe.rectTransform, StripeHeight);

            float w = size.x;
            // 카드가 좁아도 "양파 뺀 버거"가 한 줄에 들어가고, 별 9개가 줄바꿈 없이 들어가는 크기다
            AddText(font, "Name", served.Name, 22, InkColor, FontStyle.Bold,
                    new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(w - 12f, 56f));
            gradeText = AddText(font, "Grade", served.Grade.ToString(), 100, gradeColor, FontStyle.Bold,
                                new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(w, 120f));
            gradeText.gameObject.SetActive(false);
            AddText(font, "Stars", StarText(served.TotalStars, maxStars), 15, InkColor, FontStyle.Normal,
                    new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(w - 8f, 24f));
            AddText(font, "Payout", $"+{served.Payout}G", 30, InkColor, FontStyle.Bold,
                    new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(w, 40f));
        }

        // 자리를 정한다. 처음 부르면 start에서 출발해 날아온다.
        public void SetHome(Vector2 position, int sibling, Vector2 start)
        {
            home = position;
            homeSibling = sibling;
            rect.anchoredPosition = start;
            transform.SetSiblingIndex(sibling);
        }

        // delay 뒤에 등급 글자를 "탁" 찍는다. 기울기는 부르는 쪽이 정해 카드마다 조금씩 다르게 박힌다.
        public void StampGrade(float delay, float fromScale, float tilt, float duration)
        {
            StartCoroutine(StampAfter(delay, fromScale, tilt, duration));
        }

        private IEnumerator StampAfter(float delay, float fromScale, float tilt, float duration)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            yield return StampEffect.Slam(gradeText.rectTransform, StampEffect.AlphaOf(gradeText), fromScale, tilt * 2f, tilt, duration);
        }

        private void Update()
        {
            Vector2 targetPos = home + (hovered ? new Vector2(0f, hoverLift) : Vector2.zero);
            float targetScale = hovered ? hoverScale : 1f;

            // 프레임 속도와 관계없이 같은 빠르기로 따라간다. 결과창은 시간이 멈춰 있어도 움직여야 하므로 unscaled
            float t = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, targetPos, t);
            rect.localScale = Vector3.one * Mathf.Lerp(rect.localScale.x, targetScale, t);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            transform.SetAsLastSibling();   // 겹쳐 깔린 카드 위로 올라온다
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            transform.SetSiblingIndex(homeSibling);
        }

        private static string StarText(int stars, int maxStars)
        {
            var text = new System.Text.StringBuilder(maxStars);
            for (int i = 0; i < maxStars; i++) text.Append(i < stars ? StarOn : StarOff);
            return text.ToString();
        }

        private Image AddImage(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // 카드 위쪽 가장자리에 붙은 띠: 양옆을 채우고 높이만 정한다
        private static void StretchTop(RectTransform r, float height)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = new Vector2(0f, height);
            r.anchoredPosition = Vector2.zero;
        }

        private Text AddText(Font font, string name, string value, int fontSize, Color color, FontStyle style,
                             Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, anchor.y);
            r.anchoredPosition = position;
            r.sizeDelta = size;

            var text = go.GetComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
