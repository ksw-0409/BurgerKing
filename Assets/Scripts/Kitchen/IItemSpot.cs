using System.Collections.Generic;
using BurgerCoop.Core;

namespace BurgerCoop.Kitchen
{
    // E로 물건을 집거나 놓는 자리 (창고, 중앙 전달대, 쌓기대). PlayerInteractor가 가장 가까운 자리를 고른다.
    public interface IItemSpot
    {
        UnityEngine.Transform transform { get; }

        // 내 캐릭터가 대상으로 잡았고 지금 쓸 수 있으면 켠다. 매 프레임 불린다.
        void SetHighlighted(bool on);

        bool CanUse(PlayerAvatar player);

        // HUD에 띄울 E 안내 문구. 할 일이 없으면 빈 문자열
        string PromptFor(PlayerAvatar player);

        void Use(PlayerAvatar player);
    }

    public static class ItemSpots
    {
        // 씬에 켜져 있는 모든 자리. 각 자리가 OnEnable/OnDisable에서 스스로 넣고 뺀다.
        public static readonly List<IItemSpot> All = new List<IItemSpot>();

        // 공용 자리(전달대, 쌓기대)는 두 플레이어가 같이 쓰므로 호스트에 물어보고, 수락되면 손의 물건을 바꾼다.
        public static void Request(ItemSpot spot, PlayerAvatar player)
        {
            var game = GameManager.Instance;
            if (game.Commands == null || game.Commands.HasPendingRequest) return;

            game.Commands.UseSpot(spot, player.HeldStack, player.HeldTrail, outcome => Apply(player, outcome));
        }

        // Esc: 든 물건을 원래 집었던 곳으로 보낸다. 그곳이 막혀 있으면 호스트가 그 이전 자리로 보낸다.
        // 창고에서 바로 꺼낸 물건은 창고가 무한이라 손만 비운다.
        public static void PutBack(PlayerAvatar player)
        {
            var game = GameManager.Instance;
            if (player.Held == CarryItem.None || game.Commands == null || game.Commands.HasPendingRequest) return;

            ItemSpot[] trail = player.HeldTrail;
            if (trail.Length == 0 || trail[trail.Length - 1] == ItemSpot.Storage)
            {
                player.SetHeld(CarryItem.None);
                return;
            }

            game.Commands.ReturnItem(player.HeldStack, trail, outcome => Apply(player, outcome));
        }

        private static void Apply(PlayerAvatar player, ItemOutcome outcome)
        {
            if (outcome.Accepted) player.SetHeld(outcome.Held, outcome.Trail);
            else if (!string.IsNullOrEmpty(outcome.Reason)) GameManager.Instance.Notify(outcome.Reason);
        }
    }
}
