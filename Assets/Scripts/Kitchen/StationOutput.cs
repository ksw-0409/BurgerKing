using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 미니게임이 끝나고 조리대 위에 남은 결과물. 타일 위에서 천천히 위아래로 떠 있고, 빈손으로 E를 누르면 집는다.
    // 결과물은 두 플레이어가 같이 보는 주방 상태(KitchenState)에 있어 누구든 집어 갈 수 있다.
    // 싱크대처럼 여러 장(깨끗한 접시)이 나오면 겹쳐 그리고, 한 번에 전부 집는다.
    public class StationOutput : MonoBehaviour, IItemSpot
    {
        private const int IconSortingOrder = 11;   // 쌓기대 아이콘(10) 위

        [SerializeField] private StationId station = StationId.Bun;
        [SerializeField] private ItemIconSet icons;

        [Header("떠 있는 아이콘")]
        [Tooltip("조리대 중심에서 아이콘 기준 위치까지 (월드 단위). 타일의 보이는 면 가운데에 맞춘다")]
        [SerializeField] private Vector2 offset = new Vector2(0f, 0.125f);
        [SerializeField, Min(0.05f)] private float iconSize = 0.55f;
        [Tooltip("위아래로 움직이는 폭 (월드 단위, 한쪽)")]
        [SerializeField, Min(0f)] private float bobHeight = 0.06f;
        [Tooltip("위아래로 움직이는 속도 (라디안/초)")]
        [SerializeField, Min(0f)] private float bobSpeed = 2f;
        [SerializeField, Min(1f)] private float highlightScale = 1.3f;
        [SerializeField, Min(0.1f)] private float highlightSpeed = 6f;

        private static GameManager Game => GameManager.Instance;

        private StackedIcon iconView;
        private Transform iconRoot;
        private bool highlighted;
        private KitchenState subscribed;

        private ItemStack Stack => Game.State.OutputStack(station);
        private CarryItem Item => Stack.Item;

        private void Awake()
        {
            // 위아래 움직임은 부모를 옮겨서 하고, 크기 조절은 SpotIcon이 맡는다
            iconRoot = new GameObject("OutputRoot").transform;
            iconRoot.SetParent(transform, false);
            iconRoot.localPosition = offset;
            iconView = new StackedIcon(iconRoot, "OutputIcon", Vector3.zero, iconSize, IconSortingOrder, icons: icons);
        }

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

        private void Update()
        {
            iconRoot.localPosition = offset + Vector2.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
            iconView.Tick(highlighted, highlightScale, highlightSpeed);
        }

        private void Refresh()
        {
            ItemStack stack = Stack;
            iconView.Show(stack.IsEmpty || icons == null ? null : icons.SpriteOf(stack.Item), stack.Count, 1f, icons != null ? icons.ScaleOf(stack.Item) : 1f);
        }

        public void SetHighlighted(bool on) => highlighted = on;

        // 결과물이 있고 빈손이면 집는다
        public bool CanUse(PlayerAvatar player) => Item != CarryItem.None && player.Held == CarryItem.None;

        public string PromptFor(PlayerAvatar player)
        {
            if (Item == CarryItem.None) return "";
            return player.Held == CarryItem.None ? $"TAKE {CarryItemNames.WithCount(Item, Stack.Count)}" : "HANDS FULL";
        }

        public void Use(PlayerAvatar player)
        {
            if (TryGetSpot(out ItemSpot spot)) ItemSpots.Request(spot, player);
        }

        public bool Serves(ItemSpot spot, CarryItem storageItem) => TryGetSpot(out ItemSpot own) && own == spot;

        private bool TryGetSpot(out ItemSpot spot)
        {
            switch (station)
            {
                case StationId.Bun: spot = ItemSpot.BunOutput; return true;
                case StationId.Patty: spot = ItemSpot.PattyOutput; return true;
                case StationId.Prep: spot = ItemSpot.PrepOutput; return true;
                case StationId.Stack: spot = ItemSpot.StackOutput; return true;
                case StationId.Dish: spot = ItemSpot.DishOutput; return true;
                default: spot = ItemSpot.Tray; return false;
            }
        }

        private void OnEnable() => ItemSpots.All.Add(this);

        private void OnDisable()
        {
            ItemSpots.All.Remove(this);
            highlighted = false;
        }
    }
}
