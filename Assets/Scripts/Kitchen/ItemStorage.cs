using System.Collections.Generic;
using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 재료 창고 한 칸. E로 물건을 집거나 같은 물건을 도로 내려놓는다.
    // 손의 물건은 호스트가 원본을 가지므로 창고도 호스트에 요청한다. 창고 재고는 무한이다.
    // 아이콘은 띄우지 않는다. 내가 가까이 와서 쓸 수 있으면 창고 타일에 노란 테두리를 깜빡여 어느 창고인지 알린다.
    // 노랑은 들고 있는 물건의 목적지를 뜻하는 초록 테두리(DestinationOutline)와 구분하려고 쓴다.
    public class ItemStorage : MonoBehaviour, IItemSpot
    {
        public static readonly List<ItemStorage> All = new List<ItemStorage>();

        private const string HandsFullReason = "HANDS FULL";
        private const int OutlineSortingOrder = 10;   // 조리대 타일(-20~-9) 위, 플레이어 머리 위 아이콘(21) 아래

        [SerializeField] private CarryItem item = CarryItem.Bun;
        [SerializeField] private string label = "STORAGE";

        [Header("쓸 수 있을 때 테두리")]
        [Tooltip("테두리 사각형 크기 (월드 단위). 타일의 보이는 면에 맞춘다")]
        [SerializeField] private Vector2 outlineSize = Vector2.one;
        [Tooltip("창고 칸 중심에서 테두리 중심까지 (월드 단위). 창고 타일은 칸보다 반 칸 높고 아랫줄 타일이 아래쪽을 가려, 보이는 면의 중앙은 칸 중심보다 0.5 위다")]
        [SerializeField] private Vector2 outlineOffset = new Vector2(0f, 0.5f);
        [SerializeField, Min(0.01f)] private float outlineThickness = 0.08f;
        [SerializeField] private Color outlineColor = new Color(1f, 0.9f, 0.2f, 1f);
        [Tooltip("깜빡이는 속도 (초당 회전, 라디안)")]
        [SerializeField, Min(0f)] private float pulseSpeed = 6f;
        [Tooltip("깜빡일 때 가장 흐린 불투명도")]
        [SerializeField, Range(0f, 1f)] private float minAlpha = 0.35f;

        private PulsingOutline outline;

        public CarryItem Item => item;
        public string Label => label;

        private void Awake() =>
            outline = new PulsingOutline(transform, outlineSize, outlineOffset, outlineThickness, outlineColor, OutlineSortingOrder);

        private void Update() => outline.Tick(pulseSpeed, minAlpha);

        // PlayerInteractor가 내가 쓸 수 있는 창고(같은 물건을 꺼내는 다른 칸 포함)일 때 켠다
        public void SetHighlighted(bool on) => outline?.SetVisible(on);

        // 빈손이면 집고, 이 창고의 물건을 들고 있으면 되돌린다
        public bool CanUse(PlayerAvatar player) => player.Held == CarryItem.None || player.Held == item;

        public string PromptFor(PlayerAvatar player)
        {
            if (player.Held == CarryItem.None) return $"TAKE {ItemName}";
            if (player.Held == item) return $"PUT BACK {ItemName}";
            return HandsFullReason;
        }

        // 손의 물건은 호스트가 정하므로 호스트에 묻는다. 바뀐 손은 상태로 받아 그린다.
        public void Use(PlayerAvatar player)
        {
            var game = GameManager.Instance;
            if (game.Commands == null || game.Commands.HasPendingRequest) return;
            game.Commands.UseStorage(item, outcome =>
            {
                if (!outcome.Accepted && !string.IsNullOrEmpty(outcome.Reason)) game.Notify(outcome.Reason);
            });
        }

        public bool Serves(ItemSpot spot, CarryItem storageItem) => spot == ItemSpot.Storage && storageItem == item;

        private string ItemName => CarryItemNames.Of(item);

        private void OnEnable()
        {
            All.Add(this);
            ItemSpots.All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            ItemSpots.All.Remove(this);
            outline?.SetVisible(false);
        }
    }
}
