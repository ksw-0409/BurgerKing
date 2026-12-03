using System;
using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Network
{
    // 클라이언트의 명령 경로. 판정은 호스트가 하므로 요청을 보내고 응답을 기다린다.
    public class ClientCommands : IKitchenCommands
    {
        private readonly NetPeer peer;
        private int nextRequestId = 1;
        private int pendingRequestId;
        private Action<InteractOutcome> pendingCallback;
        private Action<ItemOutcome> pendingItemCallback;

        // 상호작용과 물건 요청은 한 번에 하나만 보낸다. 응답이 오기 전 손의 물건이 바뀌지 않게 하기 위해서다.
        public bool HasPendingRequest => pendingCallback != null || pendingItemCallback != null;

        public ClientCommands(NetPeer peer)
        {
            this.peer = peer;
        }

        public void Interact(StationId station, Action<InteractOutcome> onResponse)
        {
            pendingRequestId = nextRequestId++;
            pendingCallback = onResponse;
            peer.SendReliable(NetMessages.InteractRequest(pendingRequestId, station));
        }

        public void UseSpot(ItemSpot spot, ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse) =>
            SendItemRequest(ItemRequestMode.UseSpot, spot, held, trail, onResponse);

        public void ReturnItem(ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse) =>
            SendItemRequest(ItemRequestMode.PutBack, ItemSpot.Storage, held, trail, onResponse);

        private void SendItemRequest(ItemRequestMode mode, ItemSpot spot, ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse)
        {
            pendingRequestId = nextRequestId++;
            pendingItemCallback = onResponse;
            peer.SendReliable(NetMessages.ItemRequest(pendingRequestId, mode, spot, held, trail));
        }

        // 시연용 결과 변조. 에디터와 개발 빌드에서만 동작한다 (ResultTamper 참고).
        public ResultTamperMode Tamper { get; set; }

        public void SubmitResult(int sessionId, MiniGameResult result)
        {
            result = ResultTamper.Apply(Tamper, result);
            peer.SendReliable(NetMessages.MiniGameDone(sessionId, result.stars, result.value, result.log));
        }

        public void SubmitLeave(int sessionId, int partialValue, MiniGameLog log = null) =>
            peer.SendReliable(NetMessages.MiniGameLeave(sessionId, partialValue, log));

        public void OnResponse(int requestId, InteractOutcome outcome)
        {
            if (requestId != pendingRequestId || pendingCallback == null) return;

            var callback = pendingCallback;
            pendingCallback = null;
            callback(outcome);
        }

        public void OnItemResponse(int requestId, ItemOutcome outcome)
        {
            if (requestId != pendingRequestId || pendingItemCallback == null) return;

            var callback = pendingItemCallback;
            pendingItemCallback = null;
            callback(outcome);
        }
    }
}
