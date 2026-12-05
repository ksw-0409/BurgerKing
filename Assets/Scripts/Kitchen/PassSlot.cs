using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 가운데 기둥 전달대 한 칸. 재료를 1개 놓고 상대가 집어 간다. 접시는 바로 아래 접시 전달대(PlatePass)에 놓는다.
    // 칸 상태는 두 플레이어가 같이 보는 주방 상태(KitchenState)에 있고, 놓인 물건을 칸 위 아이콘으로 보여준다.
    public class PassSlot : MonoBehaviour, IItemSpot, IItemDestination
    {
        private const int IconSortingOrder = 10;   // 창고 아이콘과 같은 층

        [Tooltip("전달대 칸 번호 (0부터). KitchenSettings.passSlotCount보다 작아야 한다")]
        [SerializeField, Min(0)] private int slot;
        [SerializeField] private ItemIconSet icons;

        [Header("아이콘")]
        [Tooltip("칸 중심에서 아이콘까지의 높이 (월드 단위). 타일의 보이는 면 중앙은 칸 중심보다 0.5 위다")]
        [SerializeField] private float iconHeight = 0.5f;
        [SerializeField, Min(0.05f)] private float iconSize = 0.5f;
        [SerializeField, Min(1f)] private float highlightScale = 1.5f;
        [SerializeField, Min(0.1f)] private float highlightSpeed = 6f;

        private static GameManager Game => GameManager.Instance;

        private StackedIcon iconView;
        private bool highlighted;
        private KitchenState subscribed;

        private ItemStack Stack => Game.State.PassStack(slot);
        private CarryItem Item => Stack.Item;
        private ItemSpot Spot => (ItemSpot)((int)ItemSpot.Pass0 + slot);

        private void Awake() =>
            iconView = new StackedIcon(transform, "PassItemIcon", Vector3.up * iconHeight, iconSize, IconSortingOrder, icons: icons);

        private void Start()
        {
            subscribed = Game.State;
            subscribed.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (subscribed != null) subscribed.Changed -= Refresh;
        }

        private void Update() => iconView.Tick(highlighted, highlightScale, highlightSpeed);

        private void Refresh()
        {
            ItemStack stack = Stack;
            iconView.Show(stack.IsEmpty || icons == null ? null : icons.SpriteOf(stack.Item), stack.Count, 1f, icons != null ? icons.ScaleOf(stack.Item) : 1f);
        }

        public void SetHighlighted(bool on) => highlighted = on;

        // 들고 있으면 빈 칸에 놓고, 빈손이면 놓인 물건을 집는다
        public bool CanUse(PlayerAvatar player) =>
            player.Held != CarryItem.None ? CanPlace(player.Held) : Item != CarryItem.None;

        private bool CanPlace(CarryItem held) => Item == CarryItem.None && !CarryItemNames.IsStackable(held);

        // 목적지가 벽 건너편일 때 거쳐 가는 자리다.
        public bool IsRelay => true;

        public bool Accepts(CarryItem held) => held != CarryItem.None && CanPlace(held);

        public string PromptFor(PlayerAvatar player)
        {
            if (player.Held != CarryItem.None)
            {
                if (CarryItemNames.IsStackable(player.Held)) return KitchenRules.PlatesGoOnPlatePassReason;
                return CanPlace(player.Held) ? $"PLACE {CarryItemNames.Of(player.Held)}" : "PASS IS FULL";
            }
            return Item != CarryItem.None ? $"TAKE {CarryItemNames.WithCount(Item, Stack.Count)}" : "";
        }

        public void Use(PlayerAvatar player) => ItemSpots.Request(Spot, player);

        public bool Serves(ItemSpot spot, CarryItem storageItem) => spot == Spot;

        private void OnEnable() => ItemSpots.All.Add(this);

        private void OnDisable()
        {
            ItemSpots.All.Remove(this);
            highlighted = false;
        }
    }
}
