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

        public bool HasPendingRequest => pendingCallback != null;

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
    }
}
