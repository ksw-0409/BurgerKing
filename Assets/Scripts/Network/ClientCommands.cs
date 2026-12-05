using System;
using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Network
{
    // 클라이언트의 명령 경로. 판정은 호스트가 하므로 요청을 보내고 응답을 기다린다.
    public class ClientCommands : IKitchenCommands
    {
        // 응답 대기를 포기할 때 보이는 거절 이유
        private const string TimedOutReason = "NO RESPONSE FROM HOST";

        private readonly NetPeer peer;
        private readonly float requestTimeout;
        private float pendingElapsed;
        private int nextRequestId = 1;
        private int pendingRequestId;
        private int expiredInteractId;   // 제한 시간으로 포기한 상호작용 요청. 늦게 수락되면 연 세션을 돌려준다
        private Action<InteractOutcome> pendingCallback;
        private Action<ItemOutcome> pendingItemCallback;

        // 상호작용과 물건 요청은 한 번에 하나만 보낸다. 응답이 오기 전 손의 물건이 바뀌지 않게 하기 위해서다.
        public bool HasPendingRequest => pendingCallback != null || pendingItemCallback != null;

        // requestTimeout: 응답을 기다리는 최대 시간(초). 지나면 거절로 처리한다.
        public ClientCommands(NetPeer peer, float requestTimeout)
        {
            this.peer = peer;
            this.requestTimeout = requestTimeout;
        }

        public void Interact(StationId station, Action<InteractOutcome> onResponse)
        {
            pendingRequestId = nextRequestId++;
            pendingElapsed = 0f;
            pendingCallback = onResponse;
            peer.SendReliable(NetMessages.InteractRequest(pendingRequestId, station));
        }

        public void UseSpot(ItemSpot spot, Action<ItemOutcome> onResponse) =>
            SendItemRequest(ItemRequestMode.UseSpot, spot, CarryItem.None, onResponse);

        public void ReturnItem(Action<ItemOutcome> onResponse) =>
            SendItemRequest(ItemRequestMode.PutBack, ItemSpot.Storage, CarryItem.None, onResponse);

        public void UseStorage(CarryItem item, Action<ItemOutcome> onResponse) =>
            SendItemRequest(ItemRequestMode.Storage, ItemSpot.Storage, item, onResponse);

        private void SendItemRequest(ItemRequestMode mode, ItemSpot spot, CarryItem storageItem, Action<ItemOutcome> onResponse)
        {
            pendingRequestId = nextRequestId++;
            pendingElapsed = 0f;
            pendingItemCallback = onResponse;
            peer.SendReliable(NetMessages.ItemRequest(pendingRequestId, mode, spot, storageItem));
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

        // 매 프레임 부른다. 호스트가 응답하지 못한 요청을 제한 시간 뒤 거절로 끝내 상호작용 잠금을 푼다.
        // pendingRequestId는 그대로 두므로, 늦게 온 응답은 콜백이 비어 있거나(다음 요청 전)
        // 번호가 달라서(다음 요청 후) 아래 OnResponse/OnItemResponse에서 버려진다.
        public void ExpirePending(float deltaTime)
        {
            if (!HasPendingRequest) return;

            pendingElapsed += deltaTime;
            if (pendingElapsed < requestTimeout) return;

            var callback = pendingCallback;
            var itemCallback = pendingItemCallback;
            pendingCallback = null;
            pendingItemCallback = null;
            if (callback != null) expiredInteractId = pendingRequestId;
            callback?.Invoke(InteractOutcome.Reject(TimedOutReason));
            itemCallback?.Invoke(ItemOutcome.Reject(TimedOutReason));
        }

        public void OnResponse(int requestId, InteractOutcome outcome)
        {
            if (requestId == expiredInteractId)
            {
                ReleaseLateSession(outcome);
                return;
            }
            if (requestId != pendingRequestId || pendingCallback == null) return;

            var callback = pendingCallback;
            pendingCallback = null;
            callback(outcome);
        }

        // 포기한 뒤 호스트가 수락해 미니게임 세션을 열었다면, 클라이언트는 그 미니게임을 열지 않았으므로
        // 바로 나가기를 보내 주문 선점을 푼다. 서빙처럼 이미 끝난 결과는 되돌리지 않는다(스냅샷이 화면을 맞춘다).
        private void ReleaseLateSession(InteractOutcome outcome)
        {
            expiredInteractId = 0;
            if (outcome.Accepted && outcome.SessionId != 0) SubmitLeave(outcome.SessionId, 0);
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
