using BurgerCoop.Kitchen;

namespace BurgerCoop.Core
{
    // 호스트가 상대 플레이어에 대해 기억하는 값. 상대가 나갔다 다시 들어오면 이 값으로 되돌려 놓는다.
    // 손의 물건은 플레이어 각자의 상태라 주방 상태(KitchenState)에 없으므로 여기에 따로 둔다.
    public class PlayerSlotRecord
    {
        private ItemStack heldBeforeSession = ItemStack.Empty;
        private ItemSpot[] trailBeforeSession = ItemTrail.Empty;

        public float X { get; private set; }
        public float Y { get; private set; }
        public ItemStack Held { get; private set; } = ItemStack.Empty;
        public ItemSpot[] Trail { get; private set; } = ItemTrail.Empty;
        // 진행 중인 미니게임 세션 번호. 없으면 0이다.
        public int ActiveSessionId { get; private set; }

        public void SetPosition(float x, float y)
        {
            X = x;
            Y = y;
        }

        public void SetHeld(ItemStack held, ItemSpot[] trail)
        {
            Held = held;
            Trail = held.IsEmpty || trail == null ? ItemTrail.Empty : trail;
        }

        // 클라이언트가 알려 온 손을 반영한다. 손은 호스트가 판정한 결과로만 바뀌어야 하므로 클라이언트가 혼자 바꿀 수 있는
        // 변화(창고에서 재료를 꺼내거나 되돌리기)만 받는다. 받아들였으면 true. 거절하면 기억한 값을 그대로 둔다.
        public bool TryApplyReported(ItemStack reported)
        {
            // 이미 호스트가 반영한 변화다 (응답, 미니게임 시작 등)
            if (reported.Item == Held.Item && reported.Count == Held.Count) return true;

            // 손을 비우는 것은 버리는 쪽이라 손해만 보므로 받는다 (창고에 되돌리기 포함)
            if (reported.IsEmpty)
            {
                SetHeld(ItemStack.Empty, null);
                return true;
            }

            // 새로 생기는 물건은 빈손에서 창고 재료 1개만 인정한다. 창고는 재고가 무한이다.
            if (Held.IsEmpty && reported.Count == 1 && IsStorageItem(reported.Item))
            {
                SetHeld(reported, StorageTrail);
                return true;
            }
            return false;
        }

        // 창고(ItemStorage)에서 꺼낼 수 있는 재료
        public static bool IsStorageItem(CarryItem item) =>
            item == CarryItem.Bun || item == CarryItem.Meat || item == CarryItem.Veggie;

        private static readonly ItemSpot[] StorageTrail = { ItemSpot.Storage };

        // 미니게임이 열렸다. 미니게임은 시작할 때 손의 재료를 쓰므로, 도중에 나가면 돌려줄 물건을 지금 기억한다.
        public void OnSessionOpened(int sessionId)
        {
            ActiveSessionId = sessionId;
            heldBeforeSession = Held;
            trailBeforeSession = Trail;
        }

        // 미니게임이 열렸다. 시작할 때 들고 온 재료를 쓰므로 손을 비운다.
        public void OnSessionOpened(int sessionId, bool consumesHeld)
        {
            OnSessionOpened(sessionId);
            if (consumesHeld) SetHeld(ItemStack.Empty, null);
        }

        public void OnSessionClosed(int sessionId)
        {
            if (sessionId == ActiveSessionId) ActiveSessionId = 0;
        }

        // 도중에 나가 재료가 손에 돌아왔다. 원래 자취로 돌려준다(클라이언트도 같은 자취로 돌려놓는다).
        public void OnSessionLeft(int sessionId, ItemStack returned)
        {
            bool wasActive = sessionId == ActiveSessionId;
            OnSessionClosed(sessionId);
            if (wasActive && !returned.IsEmpty) SetHeld(returned, trailBeforeSession);
        }

        // 상대가 나갔다. 미니게임 중이었다면 진행도는 버리고 시작 직전에 들던 물건으로 되돌린다.
        // 돌려주는 값은 닫아야 할 세션 번호다(없으면 0).
        public int OnLeft()
        {
            int sessionId = ActiveSessionId;
            if (sessionId == 0) return 0;

            ActiveSessionId = 0;
            SetHeld(heldBeforeSession, trailBeforeSession);
            return sessionId;
        }
    }
}
