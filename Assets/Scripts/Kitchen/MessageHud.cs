using System.Collections.Generic;
using BurgerCoop.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 연결 끊김, 미니게임 오류, 비정상 접근 같은 시스템 알림을 화면 좌상단에 글자로 띄운다.
    // GameManager.AlertRaised만 구독한다. Notify의 개발용 영어 문구는 보여주지 않는다.
    // UI는 MatchResultScreen처럼 코드로 만들어, 씬에는 HUD Canvas 아래에 이 컴포넌트만 두면 된다.
    public class MessageHud : MonoBehaviour
    {
        private const int SortingOrder = 600;   // 결과창(500)보다 위. 결과창을 보는 중에 상대가 나가도 보인다
        private const float PanelWidth = 1200f;
        private const float LineSpacing = 6f;

        private static GameManager Game => GameManager.Instance;

        [SerializeField] private Color textColor = Color.black;
        [Tooltip("결과창의 어두운 배경 위에서도 검정 글자가 읽히도록 두르는 외곽선")]
        [SerializeField] private bool useOutline = true;
        [SerializeField] private Color outlineColor = Color.white;
        [SerializeField] private Vector2 outlineDistance = new Vector2(2f, -2f);
        [SerializeField, Min(8)] private int fontSize = 36;
        [Tooltip("화면 좌상단 모서리에서 떨어진 거리 (기준 해상도 1920x1080)")]
        [SerializeField] private Vector2 margin = new Vector2(24f, 24f);
        [SerializeField, Min(1)] private int maxLines = 3;
        [Tooltip("이 시간 동안 그대로 보인 뒤 사라지기 시작한다")]
        [SerializeField, Min(0f)] private float holdSeconds = 4f;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.5f;

        private sealed class Line
        {
            public AlertKind Kind;
            public Text Text;
            public float Left;   // 사라질 때까지 남은 시간
        }

        private readonly List<Line> lines = new List<Line>();
        private RectTransform panel;
        private Font font;
        private GameManager subscribed;

        private void Start()
        {
            subscribed = Game;
            if (subscribed == null) return;

            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, fontSize);
            BuildPanel();
            subscribed.AlertRaised += Show;
        }

        private void OnDestroy()
        {
            if (subscribed != null) subscribed.AlertRaised -= Show;
        }

        // 같은 알림이 이미 떠 있으면 줄을 늘리지 않고 표시 시간만 다시 채운다.
        // 조작 시도가 연달아 들어와도 화면이 같은 문구로 덮이지 않게 하려는 것이다.
        private void Show(AlertKind kind)
        {
            string message = AlertTexts.Of(kind);
            if (message == null || panel == null) return;

            Line line = lines.Find(l => l.Kind == kind);
            if (line == null)
            {
                if (lines.Count >= maxLines) RemoveAt(0);
                line = new Line { Kind = kind, Text = CreateText(message) };
                lines.Add(line);
            }
            line.Left = holdSeconds + fadeSeconds;
            SetAlpha(line.Text, 1f);
        }

        // 결과창에서 timeScale이 바뀌어도 같은 속도로 사라지도록 실제 시간을 쓴다.
        private void Update()
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                Line line = lines[i];
                line.Left -= Time.unscaledDeltaTime;
                if (line.Left <= 0f) RemoveAt(i);
                else SetAlpha(line.Text, Mathf.Clamp01(line.Left / fadeSeconds));
            }
        }

        private void RemoveAt(int index)
        {
            Destroy(lines[index].Text.gameObject);
            lines.RemoveAt(index);
        }

        private static void SetAlpha(Text text, float alpha)
        {
            Color color = text.color;
            color.a = alpha;
            text.color = color;   // 외곽선은 글자 알파를 따라간다 (Outline.useGraphicAlpha)
        }

        // 좌상단에 붙은 세로 목록. 자체 Canvas로 정렬 순서를 올려 결과창 위에 그린다.
        private void BuildPanel()
        {
            var go = new GameObject("Messages", typeof(RectTransform), typeof(Canvas),
                                    typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            go.transform.SetParent(transform, false);
            panel = (RectTransform)go.transform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(margin.x, -margin.y);
            panel.sizeDelta = new Vector2(PanelWidth, 0f);

            var canvas = go.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;

            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.spacing = LineSpacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            go.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private Text CreateText(string message)
        {
            var go = new GameObject("Message", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(panel, false);

            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = textColor;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;   // 주방과 결과창의 클릭을 막지 않는다
            text.text = message;

            if (useOutline)
            {
                var outline = go.AddComponent<Outline>();
                outline.effectColor = outlineColor;
                outline.effectDistance = outlineDistance;
            }
            return text;
        }

#if UNITY_EDITOR
        // 플레이 중 인스펙터의 컴포넌트 메뉴에서 모양을 확인한다.
        [ContextMenu("Test: Show All Alerts")]
        private void ShowAllForTest()
        {
            Show(AlertKind.PlayerDisconnected);
            Show(AlertKind.MiniGameError);
            Show(AlertKind.AbnormalAccess);
        }
#endif
    }
}
