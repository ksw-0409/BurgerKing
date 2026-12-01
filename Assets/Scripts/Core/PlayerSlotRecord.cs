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

        // 미니게임이 열렸다. 미니게임은 시작할 때 손의 재료를 쓰므로, 도중에 나가면 돌려줄 물건을 지금 기억한다.
        public void OnSessionOpened(int sessionId)
        {
            ActiveSessionId = sessionId;
            heldBeforeSession = Held;
            trailBeforeSession = Trail;
        }

        public void OnSessionClosed(int sessionId)
        {
            if (sessionId == ActiveSessionId) ActiveSessionId = 0;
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
