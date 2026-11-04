using BurgerCoop.Core;

namespace BurgerCoop.Kitchen
{
    // 1) 주문서 받기: 기다리는 손님의 주문서로 주문을 만든다 (미니게임 없음).
    public class OrderStation : Station
    {
        public override StationId Id => StationId.Order;

        protected override void OnAccepted(PlayerAvatar player, InteractOutcome outcome)
        {
            Order order = Game.State.FindOrder(outcome.OrderId);
            if (order != null) Game.NotifyOrderTaken(order, player);
        }
    }
}
