using System;
using BurgerCoop.Core;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Kitchen
{
    // 장소가 주방 상태를 바꾸는 경로. 호스트는 바로 실행하고, 클라이언트는 호스트에 요청한다.
    public interface IKitchenCommands
    {
        // 응답을 기다리는 요청이 있는지. 있으면 새 상호작용을 받지 않는다.
        bool HasPendingRequest { get; }

        void Interact(StationId station, Action<InteractOutcome> onResponse);
        // 전달대나 쌓기대에 든 물건을 놓거나(held가 있을 때) 집는다(빈손일 때). trail은 든 물건이 거쳐 온 자리다.
        void UseSpot(ItemSpot spot, ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse);
        // Esc: 든 물건을 거쳐 온 자리 중 가장 최근의, 받을 수 있는 곳으로 되돌린다.
        void ReturnItem(ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse);
        void SubmitResult(int sessionId, MiniGameResult result);
        void SubmitLeave(int sessionId, int partialValue);
    }

    // 규칙을 직접 실행한다. 호스트 자신과 혼자 하기 모드가 쓴다.
    public class HostCommands : IKitchenCommands
    {
        public const int HostPlayerId = 0;

        private readonly KitchenRules rules;
        private readonly Action<string> notify;
        private readonly Func<ItemStack> heldOf;

        public bool HasPendingRequest => false;

        // heldOf: 이 컴퓨터 플레이어의 손. 호스트 자신은 믿을 수 있으므로 화면의 손을 그대로 쓴다.
        public HostCommands(KitchenRules rules, Action<string> notify, Func<ItemStack> heldOf)
        {
            this.rules = rules;
            this.notify = notify;
            this.heldOf = heldOf;
        }

        public void Interact(StationId station, Action<InteractOutcome> onResponse) =>
            onResponse(rules.Interact(HostPlayerId, station, heldOf()));

        public void UseSpot(ItemSpot spot, ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse) =>
            onResponse(rules.UseSpot(spot, held, trail));

        public void ReturnItem(ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse) =>
            onResponse(rules.ReturnItem(held, trail));

        public void SubmitResult(int sessionId, MiniGameResult result) =>
            Show(rules.Complete(HostPlayerId, sessionId, result.stars, result.value));

        public void SubmitLeave(int sessionId, int partialValue) =>
            Show(rules.Leave(HostPlayerId, sessionId, partialValue));

        private void Show(string text)
        {
            if (text != null) notify(text);
        }
    }
}
