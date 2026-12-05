using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 가운데 기둥의 접시 전달대 (재료 전달대 두 칸 아래). 깨끗한 접시 칸과 더러운 접시 칸이 따로 있다.
    // 그 종류 접시를 들고 E를 누르면 전부 놓고(이미 있으면 위에 쌓인다), 빈손으로 E를 누르면 전부 집는다.
    public class PlatePass : MonoBehaviour, IItemSpot, IItemDestination
    {
        private const int IconSortingOrder = 10;   // 재료 전달대 아이콘과 같은 층

        [Tooltip("이 칸에 놓는 접시. CleanPlate 또는 DirtyPlate")]
        [SerializeField] private CarryItem plate = CarryItem.CleanPlate;
        [SerializeField] private ItemIconSet icons;

        [Header("쌓인 접시")]
        [Tooltip("칸 중심에서 맨 아래 접시까지의 높이 (월드 단위). 가운데 기둥 타일의 보이는 면 가운데는 칸 중심보다 0.5 위다")]
        [SerializeField] private float iconHeight = 0.4f;
        [SerializeField, Min(0.05f)] private float iconSize = 0.5f;
        [SerializeField, Min(1)] private int maxVisible = 5;
        [SerializeField, Min(0f)] private float stackStep = 0.08f;
        [SerializeField, Min(1f)] private float highlightScale = 1.3f;
        [SerializeField, Min(0.1f)] private float highlightSpeed = 6f;

        private static GameManager Game => GameManager.Instance;

        private StackedIcon iconView;
        private bool highlighted;
        private KitchenState subscribed;

        private int Count => Game.State.PlatesOnPass(plate);
        private ItemSpot Spot => plate == CarryItem.DirtyPlate ? ItemSpot.DirtyPlatePass : ItemSpot.CleanPlatePass;

        private void Awake() =>
            iconView = new StackedIcon(transform, "PassPlate", Vector3.up * iconHeight, iconSize, IconSortingOrder, maxVisible, stackStep, icons);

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

        private void Refresh() => iconView.Show(icons != null ? icons.SpriteOf(plate) : null, Count, 1f, icons != null ? icons.ScaleOf(plate) : 1f);

        public void SetHighlighted(bool on) => highlighted = on;

        public bool CanUse(PlayerAvatar player) =>
            player.Held == plate || (player.Held == CarryItem.None && Count > 0);

        // 목적지(싱크대, 쌓기대)가 벽 건너편일 때 거쳐 가는 자리다.
        public bool IsRelay => true;

        public bool Accepts(CarryItem held) => held == plate;

        public string PromptFor(PlayerAvatar player)
        {
            if (player.Held == plate) return $"PLACE {CarryItemNames.WithCount(plate, player.HeldCount)}";
            if (player.Held != CarryItem.None) return Count > 0 || CarryItemNames.IsStackable(player.Held) ? $"ONLY {CarryItemNames.Of(plate)} HERE" : "";
            return Count > 0 ? $"TAKE {CarryItemNames.WithCount(plate, Count)}" : "";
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
