using System.Collections.Generic;
using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 재료 창고 한 칸. E로 물건을 집거나 같은 물건을 도로 내려놓는다.
    // 들고 있는 물건은 플레이어 각자의 상태라 호스트에 묻지 않고 바로 처리한다. 창고 재고는 무한이다.
    // 무엇을 꺼내는 창고인지 알 수 있게 위에 그 물건 아이콘을 띄우고, 내가 가까이 와서 쓸 수 있으면 아이콘을 키운다.
    public class ItemStorage : MonoBehaviour, IItemSpot
    {
        public static readonly List<ItemStorage> All = new List<ItemStorage>();

        private const string HandsFullReason = "HANDS FULL";
        private const int IconSortingOrder = 10;   // 조리대 타일(-20~-9) 위, 플레이어 머리 위 아이콘(21) 아래

        [SerializeField] private CarryItem item = CarryItem.Bun;
        [SerializeField] private string label = "STORAGE";

        [Header("창고 위 아이콘")]
        [Tooltip("창고 위에 띄울 물건 이미지 (Assets/Art/Icons). 비워 두면 띄우지 않는다")]
        [SerializeField] private Sprite icon;
        [Tooltip("창고 칸 중심에서 아이콘까지의 높이 (월드 단위). 창고 타일은 칸보다 반 칸 높고 아랫줄 타일이 아래쪽을 가려, 보이는 면의 중앙은 칸 중심보다 0.5 위다")]
        [SerializeField] private float iconHeight = 0.5f;
        [Tooltip("아이콘 크기 (월드 단위)")]
        [SerializeField, Min(0.05f)] private float iconSize = 0.5f;
        [Tooltip("쓸 수 있을 때 아이콘 크기 배율")]
        [SerializeField, Min(1f)] private float highlightScale = 1.5f;
        [Tooltip("커지고 작아지는 속도 (초당 배율 변화량)")]
        [SerializeField, Min(0.1f)] private float highlightSpeed = 6f;

        private SpotIcon iconView;
        private bool highlighted;

        public CarryItem Item => item;
        public string Label => label;

        private void Awake()
        {
            if (icon == null) return;
            iconView = new SpotIcon(transform, "StorageIcon", Vector3.up * iconHeight, iconSize, IconSortingOrder);
            iconView.Show(icon);
        }

        private void Update() => iconView?.Tick(highlighted, highlightScale, highlightSpeed);

        public void SetHighlighted(bool on) => highlighted = on;

        // 빈손이면 집고, 이 창고의 물건을 들고 있으면 되돌린다
        public bool CanUse(PlayerAvatar player) => player.Held == CarryItem.None || player.Held == item;

        public string PromptFor(PlayerAvatar player)
        {
            if (player.Held == CarryItem.None) return $"TAKE {ItemName}";
            if (player.Held == item) return $"PUT BACK {ItemName}";
            return HandsFullReason;
        }

        public void Use(PlayerAvatar player)
        {
            if (player.Held == CarryItem.None) player.SetHeld(new ItemStack(item, 1), StorageTrail);
            else if (player.Held == item) player.SetHeld(CarryItem.None);
            else GameManager.Instance.Notify(HandsFullReason);
        }

        private string ItemName => CarryItemNames.Of(item);

        // 창고에서 꺼낸 물건은 Esc로 내려놓으면 창고로 돌아간다
        private static readonly ItemSpot[] StorageTrail = { ItemSpot.Storage };

        private void OnEnable()
        {
            All.Add(this);
            ItemSpots.All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            ItemSpots.All.Remove(this);
            highlighted = false;
        }
    }
}
