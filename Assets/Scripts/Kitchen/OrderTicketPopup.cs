using BurgerCoop.Core;
using System.Collections;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 주문서를 받으면 종이 주문서(버거 이름 / 등급별 가격 / 재료 목록)가 날아와 잠깐 보이고 빠르게 닫힌다.
    // 주문서 모양은 OrderTicket 프리팹(OrderTicketView)이고, 이 컴포넌트는 그걸 띄우는 모션만 맡는다. Canvas 아래의 빈 오브젝트에 붙인다.
    public class OrderTicketPopup : MonoBehaviour
    {
        [SerializeField] private OrderTicketView ticketPrefab;

        [Header("위치 / 크기")]
        [Tooltip("주문서 전체 크기 배율")]
        [SerializeField, Min(0.5f)] private float ticketScale = 1.6f;
        [Tooltip("멈추는 자리 (Canvas 중앙 기준)")]
        [SerializeField] private Vector2 restPosition = new Vector2(0f, 0f);
        [Tooltip("날아오기 시작하는 자리: 멈추는 자리에서 얼마나 떨어져 있는지 (기본: 12시 방향 화면 밖)")]
        [SerializeField] private Vector2 enterOffset = new Vector2(0f, 1100f);
        [Tooltip("사라질 때 날아가는 거리 (기본: 3시 방향 화면 밖)")]
        [SerializeField] private Vector2 exitOffset = new Vector2(1400f, 0f);

        [Header("모션")]
        [SerializeField, Min(0.05f)] private float flyInDuration = 0.3f;
        [SerializeField, Min(0f)] private float overshoot = 1.1f;
        [SerializeField] private float enterTilt = 8f;
        [Tooltip("다 도착한 뒤 확인할 수 있게 머무는 시간 (Space로 건너뛸 수 있다)")]
        [SerializeField, Min(0f)] private float holdSeconds = 0.7f;
        [SerializeField, Min(0.05f)] private float closeDuration = 0.12f;
        [Tooltip("날아가며 기울어지는 각도")]
        [SerializeField] private float exitTilt = -14f;

        private OrderTicketView ticket;
        private RectTransform panel;
        private CanvasGroup group;
        private Coroutine routine;
        private PlayerAvatar frozen;   // 보여주는 동안 움직이지 못하게 잡아 둔 플레이어

        private void Awake()
        {
            ticket = Instantiate(ticketPrefab, transform);
            panel = ticket.Rect;
            group = ticket.Group;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.OrderTaken += Show;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.OrderTaken -= Show;
            Unfreeze();
        }

        public void Show(Order order, PlayerAvatar player)
        {
            ticket.Fill(order);
            if (routine != null) StopCoroutine(routine);
            Freeze(player);
            routine = StartCoroutine(Play());
        }

        private void Freeze(PlayerAvatar player)
        {
            Unfreeze();
            frozen = player;
            if (frozen != null) frozen.SetMovementLocked(true);
        }

        private void Unfreeze()
        {
            if (frozen != null) frozen.SetMovementLocked(false);
            frozen = null;
        }

        // ---------------- 모션 ----------------

        private IEnumerator Play()
        {
            panel.gameObject.SetActive(true);
            group.alpha = 1f;

            Vector2 from = restPosition + enterOffset;
            yield return UiTween.Animate(flyInDuration, t =>
            {
                // 빠르게 달려들어 살짝 지나쳤다가 자리를 잡는다
                float e = StackAssemblyView.EaseOutBack(t, overshoot);
                panel.anchoredPosition = Vector2.LerpUnclamped(from, restPosition, e);
                panel.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(enterTilt, 0f, e));
                panel.localScale = Vector3.one * (ticketScale * Mathf.Lerp(0.85f, 1f, t));
            });
            panel.anchoredPosition = restPosition;
            panel.localRotation = Quaternion.identity;
            panel.localScale = Vector3.one * ticketScale;

            yield return UiTween.WaitOrSpace(holdSeconds);   // Space로 바로 넘길 수 있다

            Unfreeze();   // 주문서가 떠나기 시작하면 다시 움직일 수 있다
            Vector2 start = restPosition;
            yield return UiTween.Animate(closeDuration, t =>
            {
                float e = t * t;   // 가속하며 3시 방향으로 휙 날아간다
                panel.anchoredPosition = start + exitOffset * e;
                panel.localRotation = Quaternion.Euler(0f, 0f, exitTilt * e);
            });

            panel.gameObject.SetActive(false);
            routine = null;
        }
    }
}
