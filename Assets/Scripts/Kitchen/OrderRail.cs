using System.Collections;
using System.Collections.Generic;
using BurgerCoop.Core;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 진행 중인 주문서를 화면 하단에 왼쪽부터 오래된 순으로 늘어놓는다. 하단에서는 제목 줄만 화면 안에 보이고
    // 가격과 재료 목록은 화면 아래 밖으로 내려가 화면을 가리지 않는다.
    // 새 주문서는 돌아다니는 중이면 왼쪽에 작게 떴다가 하단 자리로 슝 들어가고, 미니게임 중이면 자리에 바로 생긴다.
    // 서빙되어 사라진 주문서는 오른쪽으로 날아간다. 가격은 ReceiptPopup이 따로 보여준다.
    // 주문 목록이 바뀔 때마다 이전 목록과 비교하므로 호스트와 클라이언트(스냅샷)에서 똑같이 동작한다. Canvas 아래의 빈 오브젝트에 붙인다.
    public class OrderRail : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;
        private const int ProbeOrderId = 99;   // 제목 높이를 잴 때 쓰는 번호. 두 자리로 실제 번호와 폭을 비슷하게 맞춘다

        [SerializeField] private OrderTicketView ticketPrefab;

        [Header("하단 줄")]
        [Tooltip("하단에 놓인 주문서 크기 배율")]
        [SerializeField, Min(0.1f)] private float railScale = 0.8f;
        [Tooltip("주문서 사이 간격 (주문서 중심 사이 거리)")]
        [SerializeField, Min(10f)] private float slotSpacing = 310f;
        [Tooltip("가장 긴 제목이 끝난 뒤로 더 보이게 하는 높이. 이 아래는 화면 밖으로 나간다")]
        [SerializeField] private float peekPadding = 24f;
        [Tooltip("앞 주문서가 빠졌을 때 빈자리를 메우는 시간")]
        [SerializeField, Min(0.05f)] private float shiftDuration = 0.2f;

        [Header("새 주문 (돌아다니는 중)")]
        [Tooltip("처음 뜨는 자리. 주문서 위쪽 가장자리 위치다 (화면 아래 가운데 기준)")]
        [SerializeField] private Vector2 introPosition = new Vector2(-760f, 700f);
        [SerializeField, Min(0.1f)] private float introScale = 0.8f;
        [SerializeField, Min(0.05f)] private float popDuration = 0.18f;
        [SerializeField, Min(0f)] private float overshoot = 1.1f;
        [Tooltip("왼쪽에 떠서 머무는 시간")]
        [SerializeField, Min(0f)] private float introHold = 0.6f;
        [Tooltip("하단 자리로 들어가는 시간")]
        [SerializeField, Min(0.05f)] private float dropDuration = 0.3f;
        [Tooltip("들어가는 동안 기울어지는 최대 각도")]
        [SerializeField] private float dropTilt = -10f;

        [Header("서빙되어 사라짐")]
        [Tooltip("사라질 때 날아가는 거리 (기본: 3시 방향 화면 밖)")]
        [SerializeField] private Vector2 exitOffset = new Vector2(1600f, 0f);
        [SerializeField, Min(0.05f)] private float exitDuration = 0.22f;
        [SerializeField] private float exitTilt = -14f;

        // 하단 줄의 주문서 한 장
        private class Slot
        {
            public int OrderId;
            public RectTransform Rect;
            public Coroutine Motion;
            public bool Settled;     // 등장 연출이 끝나 줄에 자리 잡았다
            public Vector2 Target;   // 자리 잡은 위치 (빈자리 메우기 판단용)
        }

        private readonly List<Slot> slots = new List<Slot>();       // 주문 순서와 같다
        private readonly HashSet<int> liveIds = new HashSet<int>();
        private float peekHeight;   // 하단에서 화면 안에 남는 높이. 모든 주문서가 같다

        private void Awake()
        {
            // 자식 주문서가 화면 아래 가운데를 기준으로 놓이도록 Canvas 전체를 덮는다
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void Start()
        {
            if (Game == null) return;
            peekHeight = MeasurePeekHeight();
            Game.State.Changed += Sync;
            Sync();
        }

        private void OnDestroy()
        {
            if (Game != null && Game.State != null) Game.State.Changed -= Sync;
        }

        // 현재 주문 목록에 맞춰 사라진 주문서는 내보내고, 새 주문서는 들여오고, 나머지는 자리를 맞춘다.
        private void Sync()
        {
            IReadOnlyList<Order> orders = Game.State.Orders;

            liveIds.Clear();
            foreach (var order in orders) liveIds.Add(order.Id);

            for (int i = slots.Count - 1; i >= 0; i--)
            {
                if (liveIds.Contains(slots[i].OrderId)) continue;
                Slot gone = slots[i];
                slots.RemoveAt(i);
                Run(gone, Leave(gone));
            }

            for (int i = 0; i < orders.Count; i++)
            {
                if (IndexOf(orders[i].Id) >= 0) continue;
                Slot slot = CreateSlot(orders[i]);
                slots.Insert(Mathf.Min(i, slots.Count), slot);
                Run(slot, Game.Session.IsPlaying ? PopInPlace(slot) : FlyInFromLeft(slot));
            }

            RefreshTargets();
        }

        // 자리 잡은 주문서 중 자기 칸이 바뀐 것만 새 칸으로 옮긴다.
        private void RefreshTargets()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                Vector2 target = SlotPosition(i);
                if (!slot.Settled || slot.Target == target) continue;
                Run(slot, Shift(slot, target));
            }
        }

        private Slot CreateSlot(Order order)
        {
            OrderTicketView view = Instantiate(ticketPrefab, transform);
            view.Fill(order);

            RectTransform rect = view.Rect;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);   // 위쪽 가장자리 기준. 아래로 길어지는 부분이 화면 밖으로 나간다
            rect.localScale = Vector3.zero;
            return new Slot { OrderId = order.Id, Rect = rect };
        }

        // 제목이 짧으면 한 줄, 길면 두 줄이라 주문서마다 제목 높이가 다르다. 모든 주문서가 같은 높이만큼 보이도록
        // 메뉴 전체를 한 번씩 채워 보고 가장 높은 제목을 기준으로 삼는다. 잠깐 만든 주문서는 화면 밖에 두었다가 지운다.
        private float MeasurePeekHeight()
        {
            OrderTicketView probe = Instantiate(ticketPrefab, transform);
            probe.Rect.anchoredPosition = new Vector2(0f, -10000f);

            int menuCount = Mathf.Max(Game.Settings.menu != null ? Game.Settings.menu.Length : 0, 1);
            float tallest = 0f;
            for (int i = 0; i < menuCount; i++)
            {
                probe.Fill(new Order(ProbeOrderId, Game.ResolveRecipe(i)));
                tallest = Mathf.Max(tallest, probe.HeaderHeight);
            }

            Destroy(probe.gameObject);
            return tallest * railScale + peekPadding;
        }

        // 최대 주문 수만큼의 칸을 화면 가운데 기준으로 고르게 나눈다. 0번 칸이 가장 왼쪽이다.
        // 위쪽 가장자리를 제목 높이만큼만 올려 두어 제목만 화면 안에 남긴다.
        private Vector2 SlotPosition(int index)
        {
            float center = (Game.State.MaxActiveOrders - 1) * 0.5f;
            return new Vector2((index - center) * slotSpacing, peekHeight);
        }

        private int IndexOf(int orderId)
        {
            for (int i = 0; i < slots.Count; i++) if (slots[i].OrderId == orderId) return i;
            return -1;
        }

        private void Run(Slot slot, IEnumerator motion)
        {
            if (slot.Motion != null) StopCoroutine(slot.Motion);
            slot.Motion = StartCoroutine(motion);
        }

        private void Settle(Slot slot, Vector2 position)
        {
            slot.Rect.anchoredPosition = position;
            slot.Rect.localRotation = Quaternion.identity;
            slot.Rect.localScale = Vector3.one * railScale;
            slot.Target = position;
            slot.Settled = true;
            slot.Motion = null;
        }

        // ---------------- 모션 ----------------

        // 미니게임 중: 화면을 가로지르지 않고 자기 칸에서 톡 튀어나온다.
        private IEnumerator PopInPlace(Slot slot)
        {
            Vector2 target = SlotPosition(IndexOf(slot.OrderId));
            slot.Rect.anchoredPosition = target;
            yield return UiTween.Animate(popDuration, t =>
                slot.Rect.localScale = Vector3.one * (railScale * StackAssemblyView.EaseOutBack(t, overshoot)));

            Settle(slot, target);
            RefreshTargets();
        }

        // 돌아다니는 중: 왼쪽에 작게 떠서 잠깐 보인 뒤 하단 자기 칸으로 슝 들어간다.
        private IEnumerator FlyInFromLeft(Slot slot)
        {
            slot.Rect.anchoredPosition = introPosition;
            yield return UiTween.Animate(popDuration, t =>
                slot.Rect.localScale = Vector3.one * (introScale * StackAssemblyView.EaseOutBack(t, overshoot)));

            yield return new WaitForSeconds(introHold);

            // 머무는 동안 앞 주문이 빠졌을 수 있어 들어가기 직전에 칸을 정한다. 내려가며 몸통이 화면 밖으로 빠진다
            Vector2 target = SlotPosition(IndexOf(slot.OrderId));
            yield return UiTween.Animate(dropDuration, t =>
            {
                float e = t * t * (3f - 2f * t);   // 천천히 출발해 빠르게 들어가고 끝에서 멈춘다
                slot.Rect.anchoredPosition = Vector2.Lerp(introPosition, target, e);
                slot.Rect.localScale = Vector3.one * Mathf.Lerp(introScale, railScale, e);
                slot.Rect.localRotation = Quaternion.Euler(0f, 0f, dropTilt * Mathf.Sin(Mathf.PI * t));
            });

            Settle(slot, target);
            RefreshTargets();   // 들어가는 동안 칸이 또 바뀌었으면 맞춘다
        }

        private IEnumerator Shift(Slot slot, Vector2 target)
        {
            slot.Target = target;
            Vector2 from = slot.Rect.anchoredPosition;
            yield return UiTween.Animate(shiftDuration, t =>
            {
                float e = 1f - (1f - t) * (1f - t);
                slot.Rect.anchoredPosition = Vector2.Lerp(from, target, e);
            });
            Settle(slot, target);
        }

        // 서빙: 가속하며 오른쪽으로 샥 날아가 사라진다.
        private IEnumerator Leave(Slot slot)
        {
            Vector2 from = slot.Rect.anchoredPosition;
            float fromAngle = slot.Rect.localEulerAngles.z;
            yield return UiTween.Animate(exitDuration, t =>
            {
                float e = t * t;
                slot.Rect.anchoredPosition = from + exitOffset * e;
                slot.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(fromAngle, exitTilt, e));
            });
            Destroy(slot.Rect.gameObject);
        }
    }
}
