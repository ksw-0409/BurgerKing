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
        // 손의 물건은 호스트 상태가 원본이라 요청에 싣지 않는다. 바뀐 손은 상태(스냅샷)로 받는다.
        // 전달대나 쌓기대에 든 물건을 놓거나(들고 있을 때) 집는다(빈손일 때).
        void UseSpot(ItemSpot spot, Action<ItemOutcome> onResponse);
        // Esc: 든 물건을 거쳐 온 자리 중 가장 최근의, 받을 수 있는 곳으로 되돌린다.
        void ReturnItem(Action<ItemOutcome> onResponse);
        // 창고 칸: 빈손이면 item을 꺼내고, item을 들고 있으면 도로 넣는다.
        void UseStorage(CarryItem item, Action<ItemOutcome> onResponse);
        // result.log는 비호스트가 보내는 입력 기록이다. 호스트가 같은 Logic으로 다시 계산해 결과를 확인한다.
        void SubmitResult(int sessionId, MiniGameResult result);
        // log: 마친 만큼을 인정하는 설거지의 입력 기록. 나머지는 null
        void SubmitLeave(int sessionId, int partialValue, MiniGameLog log = null);
    }

    // 규칙을 직접 실행한다. 호스트 자신과 혼자 하기 모드가 쓴다.
    public class HostCommands : IKitchenCommands
    {
        public const int HostPlayerId = 0;

        private readonly KitchenRules rules;
        private readonly Action<string> notify;

        public bool HasPendingRequest => false;

        public HostCommands(KitchenRules rules, Action<string> notify)
        {
            this.rules = rules;
            this.notify = notify;
        }

        public void Interact(StationId station, Action<InteractOutcome> onResponse) =>
            onResponse(rules.Interact(HostPlayerId, station));

        public void UseSpot(ItemSpot spot, Action<ItemOutcome> onResponse) =>
            onResponse(rules.UseSpot(HostPlayerId, spot));

        public void ReturnItem(Action<ItemOutcome> onResponse) =>
            onResponse(rules.ReturnItem(HostPlayerId));

        public void UseStorage(CarryItem item, Action<ItemOutcome> onResponse) =>
            onResponse(rules.UseStorage(HostPlayerId, item));

        public void SubmitResult(int sessionId, MiniGameResult result) =>
            Show(rules.Complete(HostPlayerId, sessionId, result.stars, result.value));

        // 호스트는 신뢰 기준이라 기록을 확인하지 않는다
        public void SubmitLeave(int sessionId, int partialValue, MiniGameLog log = null) =>
            Show(rules.Leave(HostPlayerId, sessionId, partialValue));

        private void Show(string text)
        {
            if (text != null) notify(text);
        }
    }
}
