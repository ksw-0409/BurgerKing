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

        // 이 자리가 그 요청의 대상인지. 호스트가 비호스트 요청의 상호작용 거리를 잴 때 쓴다.
        // storageItem은 창고 요청(spot이 Storage)일 때 꺼내려는 물건이다.
        bool Serves(ItemSpot spot, CarryItem storageItem);
    }

    public static class ItemSpots
    {
        // 씬에 켜져 있는 모든 자리. 각 자리가 OnEnable/OnDisable에서 스스로 넣고 뺀다.
        public static readonly List<IItemSpot> All = new List<IItemSpot>();

        // 공용 자리(전달대, 쌓기대)는 두 플레이어가 같이 쓰므로 호스트에 물어본다. 손의 물건은 호스트가 바꾼다.
        public static void Request(ItemSpot spot, PlayerAvatar player)
        {
            var game = GameManager.Instance;
            if (game.Commands == null || game.Commands.HasPendingRequest) return;

            game.Commands.UseSpot(spot, ShowRejection);
        }

        // Esc: 든 물건을 원래 집었던 곳으로 보낸다. 그곳이 막혀 있으면 호스트가 그 이전 자리로 보낸다.
        // 창고에서 바로 꺼낸 물건은 창고가 무한이라 손만 비운다 (호스트 규칙이 판정한다).
        public static void PutBack(PlayerAvatar player)
        {
            var game = GameManager.Instance;
            if (player.Held == CarryItem.None || game.Commands == null || game.Commands.HasPendingRequest) return;

            game.Commands.ReturnItem(ShowRejection);
        }

        // 수락되면 바뀐 손은 상태로 받아 그리므로 여기서는 거절 문구만 띄운다.
        private static void ShowRejection(ItemOutcome outcome)
        {
            if (!outcome.Accepted && !string.IsNullOrEmpty(outcome.Reason)) GameManager.Instance.Notify(outcome.Reason);
        }
    }
}
