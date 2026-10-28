using BurgerCoop.Core;
using System.Collections;
using BurgerCoop.MiniGames;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    public enum SideOrderStyle
    {
        Label = 0,    // 버거 이름과 주문 번호만 (번/패티: 화면을 가리지 않게)
        Ticket = 1,   // 전체 주문서 (쌓기: 재료 목록이 필요하다)
    }

    // 미니게임을 하는 동안 지금 만드는 주문을 보여준다.
    // Label은 12시 상단에 "버거 이름  #3"만, Ticket은 오른쪽에 OrderTicket 프리팹 전체를 띄운다.
    public class SideOrderPanel : MonoBehaviour
    {
        [SerializeField] private OrderTicketView ticketPrefab;

        [Header("전체 주문서 (Ticket)")]
        [SerializeField, Min(0.5f)] private float ticketScale = 1.2f;
        [Tooltip("멈춰 있는 자리 (Canvas 중앙 기준)")]
        [SerializeField] private Vector2 ticketPosition = new Vector2(700f, 0f);
        [Tooltip("나타나고 사라질 때 이만큼 오른쪽 바깥에서 슥 들어온다")]
        [SerializeField] private float slideDistance = 300f;
        [SerializeField, Min(0.05f)] private float slideDuration = 0.15f;

        [Header("주문 번호 (Label)")]
        [SerializeField] private Vector2 labelPosition = new Vector2(0f, 480f);
        [SerializeField] private Vector2 labelSize = new Vector2(460f, 64f);
        [SerializeField] private Color labelPaper = new Color(0.98f, 0.95f, 0.84f, 1f);
        [SerializeField] private Color labelInk = new Color(0.2f, 0.14f, 0.1f, 1f);

        private OrderTicketView ticket;
        private RectTransform panel;
        private RectTransform label;
        private Text labelText;
        private Coroutine routine;

        private void Awake()
        {
            ticket = Instantiate(ticketPrefab, transform);
            panel = ticket.Rect;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.localScale = Vector3.one * ticketScale;
            panel.gameObject.SetActive(false);

            BuildLabel();
            label.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.SideOrderChanged += OnChanged;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.SideOrderChanged -= OnChanged;
        }

        private void OnChanged(Order order, SideOrderStyle style)
        {
            if (routine != null) StopCoroutine(routine);

            if (order == null)
            {
                label.gameObject.SetActive(false);
                routine = panel.gameObject.activeSelf ? StartCoroutine(Slide(false)) : null;
                return;
            }

            if (style == SideOrderStyle.Label)
            {
                panel.gameObject.SetActive(false);
                labelText.text = $"{order.Info.Name}  #{order.Id}  {PattyDonenessInfo.NameOf(order.Info.Doneness)}";
                label.gameObject.SetActive(true);
                routine = null;
            }
            else
            {
                label.gameObject.SetActive(false);
                ticket.Fill(order);
                routine = StartCoroutine(Slide(true));
            }
        }

        private IEnumerator Slide(bool show)
        {
            Vector2 away = ticketPosition + Vector2.right * slideDistance;
            Vector2 from = panel.gameObject.activeSelf ? panel.anchoredPosition : (show ? away : ticketPosition);
            Vector2 to = show ? ticketPosition : away;
            if (show) panel.gameObject.SetActive(true);

            yield return UiTween.Animate(slideDuration, t =>
            {
                float e = 1f - (1f - t) * (1f - t);
                panel.anchoredPosition = Vector2.Lerp(from, to, e);
            });

            if (!show) panel.gameObject.SetActive(false);
            routine = null;
        }

        private void BuildLabel()
        {
            var go = new GameObject("OrderLabel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            label = (RectTransform)go.transform;
            label.anchorMin = label.anchorMax = label.pivot = new Vector2(0.5f, 0.5f);
            label.sizeDelta = labelSize;
            label.anchoredPosition = labelPosition;
            var bg = go.GetComponent<Image>();
            bg.color = labelPaper;
            bg.raycastTarget = false;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(label, false);
            var rt = (RectTransform)textGo.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            labelText = textGo.GetComponent<Text>();
            labelText.font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 20);
            labelText.fontSize = 34;
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.color = labelInk;
            labelText.raycastTarget = false;
        }
    }
}
