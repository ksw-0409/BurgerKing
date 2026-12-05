using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 접시 반환구. 서빙할 때마다 더러운 접시가 1장씩 쌓이고, 빈손으로 E를 누르면 전부 집는다.
    // 더러운 접시를 들고 E를 누르면 도로 내려놓는다. 접시 수는 두 플레이어가 같이 보는 주방 상태(DirtyPlates)다.
    public class PlateReturn : MonoBehaviour, IItemSpot
    {
        private const int IconSortingOrder = 10;   // 창고 아이콘과 같은 층

        [SerializeField] private ItemIconSet icons;

        [Header("쌓인 접시")]
        [Tooltip("칸 중심에서 맨 아래 접시까지의 높이 (월드 단위). 벽 열 타일의 보이는 면 가운데는 칸 중심보다 0.5 위다")]
        [SerializeField] private float iconHeight = 0.35f;
        [SerializeField, Min(0.05f)] private float iconSize = 0.5f;
        [Tooltip("최대 몇 장까지 겹쳐 그릴지")]
        [SerializeField, Min(1)] private int maxVisible = 5;
        [Tooltip("한 장마다 올라가는 높이 (월드 단위)")]
        [SerializeField, Min(0f)] private float stackStep = 0.08f;
        [SerializeField, Min(1f)] private float highlightScale = 1.3f;
        [SerializeField, Min(0.1f)] private float highlightSpeed = 6f;

        private static GameManager Game => GameManager.Instance;

        private StackedIcon iconView;
        private bool highlighted;
        private KitchenState subscribed;

        private int Count => Game.State.DirtyPlates;

        private void Awake() =>
            iconView = new StackedIcon(transform, "ReturnPlate", Vector3.up * iconHeight, iconSize, IconSortingOrder, maxVisible, stackStep, icons);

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

        private void Refresh() => iconView.Show(icons != null ? icons.SpriteOf(CarryItem.DirtyPlate) : null, Count, 1f, icons != null ? icons.ScaleOf(CarryItem.DirtyPlate) : 1f);

        public void SetHighlighted(bool on) => highlighted = on;

        // 빈손이면 쌓인 접시를 집고, 더러운 접시를 들고 있으면 되돌린다
        public bool CanUse(PlayerAvatar player) =>
            player.Held == CarryItem.DirtyPlate || (player.Held == CarryItem.None && Count > 0);

        public string PromptFor(PlayerAvatar player)
        {
            if (player.Held == CarryItem.DirtyPlate) return $"PUT BACK {CarryItemNames.WithCount(player.Held, player.HeldCount)}";
            if (player.Held != CarryItem.None) return Count > 0 ? "HANDS FULL" : "";
            return Count > 0 ? $"TAKE {CarryItemNames.WithCount(CarryItem.DirtyPlate, Count)}" : "";
        }

        public void Use(PlayerAvatar player) => ItemSpots.Request(ItemSpot.PlateReturn, player);

        public bool Serves(ItemSpot spot, CarryItem storageItem) => spot == ItemSpot.PlateReturn;

        private void OnEnable() => ItemSpots.All.Add(this);

        private void OnDisable()
        {
            ItemSpots.All.Remove(this);
            highlighted = false;
        }
    }
}
