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
        void SubmitResult(int sessionId, MiniGameResult result);
        void SubmitLeave(int sessionId, int partialValue);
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
