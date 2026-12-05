using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 쌓기대. 자른 번, 다진 야채, 구운 패티를 하나씩 E로 놓고, 셋이 다 놓이면 쌓기를 할 수 있다.
    // 깨끗한 접시도 들고 온 만큼 한 번에 놓는다. 접시 재고는 여기 그리지 않고 화면 아래 PlateStockView가 보여준다.
    // 놓인 재료는 진하게, 아직 없는 재료는 흐리게 쌓기대 위에 나란히 보여준다. 놓을 수 있으면 줄 전체를 키운다.
    public class StackTray : MonoBehaviour, IItemSpot, IItemDestination
    {
        private const int IconSortingOrder = 10;   // 창고 아이콘과 같은 층

        [SerializeField] private ItemIconSet icons;

        [Header("아이콘")]
        [Tooltip("쌓기대 중심에서 아이콘 줄까지의 높이 (월드 단위)")]
        [SerializeField] private float iconHeight = 0.5f;
        [Tooltip("아이콘 사이 간격 (월드 단위)")]
        [SerializeField] private float iconSpacing = 0.55f;
        [SerializeField, Min(0.05f)] private float iconSize = 0.45f;
        [Tooltip("아직 놓이지 않은 재료 아이콘의 불투명도")]
        [SerializeField, Range(0f, 1f)] private float missingAlpha = 0.3f;
        [SerializeField, Min(1f)] private float highlightScale = 1.3f;
        [SerializeField, Min(0.1f)] private float highlightSpeed = 6f;

        private static GameManager Game => GameManager.Instance;

        private SpotIcon[] iconViews;
        private bool highlighted;
        private KitchenState subscribed;

        private void Awake()
        {
            var items = KitchenState.TrayItems;
            iconViews = new SpotIcon[items.Length];
            float left = -(items.Length - 1) * 0.5f * iconSpacing;
            for (int i = 0; i < items.Length; i++)
            {
                var position = new Vector3(left + i * iconSpacing, iconHeight, 0f);
                iconViews[i] = new SpotIcon(transform, $"TrayIcon_{items[i]}", position, iconSize, IconSortingOrder, icons);
            }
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
            foreach (var view in iconViews) view.Tick(highlighted, highlightScale, highlightSpeed);
        }

        private void Refresh()
        {
            var items = KitchenState.TrayItems;
            for (int i = 0; i < items.Length; i++)
            {
                Sprite sprite = icons != null ? icons.SpriteOf(items[i]) : null;
                iconViews[i].Show(sprite, Game.State.TrayHas(items[i]) ? 1f : missingAlpha, icons != null ? icons.ScaleOf(items[i]) : 1f);
            }
        }

        public void SetHighlighted(bool on) => highlighted = on;

        public bool CanUse(PlayerAvatar player) => Accepts(player.Held);

        public bool IsRelay => false;

        public bool Accepts(CarryItem held) =>
            held == CarryItem.CleanPlate || (KitchenState.IsTrayItem(held) && !Game.State.TrayHas(held));

        public string PromptFor(PlayerAvatar player)
        {
            if (player.Held == CarryItem.None) return "";
            if (player.Held == CarryItem.CleanPlate) return $"PLACE {CarryItemNames.WithCount(player.Held, player.HeldCount)}";
            if (!KitchenState.IsTrayItem(player.Held)) return KitchenRules.TrayTakesReason;
            if (Game.State.TrayHas(player.Held)) return "ALREADY ON THE TRAY";
            return $"PLACE {CarryItemNames.Of(player.Held)} ON TRAY";
        }

        public void Use(PlayerAvatar player) => ItemSpots.Request(ItemSpot.Tray, player);

        public bool Serves(ItemSpot spot, CarryItem storageItem) => spot == ItemSpot.Tray;

        private void OnEnable() => ItemSpots.All.Add(this);

        private void OnDisable()
        {
            ItemSpots.All.Remove(this);
            highlighted = false;
        }
    }
}
