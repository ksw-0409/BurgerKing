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

        // 손과 자취는 보내지 않는다. 호스트가 기억한 값으로 판정하고, 응답의 Held가 내 손을 바로잡는다.
        public void UseSpot(ItemSpot spot, ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse) =>
            SendItemRequest(ItemRequestMode.UseSpot, spot, onResponse);

        public void ReturnItem(ItemStack held, ItemSpot[] trail, Action<ItemOutcome> onResponse) =>
            SendItemRequest(ItemRequestMode.PutBack, ItemSpot.Storage, onResponse);

        private void SendItemRequest(ItemRequestMode mode, ItemSpot spot, Action<ItemOutcome> onResponse)
        {
            pendingRequestId = nextRequestId++;
            pendingItemCallback = onResponse;
            peer.SendReliable(NetMessages.ItemRequest(pendingRequestId, mode, spot));
        }

        public void SubmitResult(int sessionId, MiniGameResult result) =>
            peer.SendReliable(NetMessages.MiniGameDone(sessionId, result.stars, result.value));

        public void SubmitLeave(int sessionId, int partialValue) =>
            peer.SendReliable(NetMessages.MiniGameLeave(sessionId, partialValue));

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
