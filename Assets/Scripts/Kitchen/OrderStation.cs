using BurgerCoop.Core;

namespace BurgerCoop.Kitchen
{
    // 1) 주문서 받기: 기다리는 손님의 주문서로 주문을 만든다 (미니게임 없음).
    public class OrderStation : Station
    {
        public override bool CanInteract(PlayerAvatar player, out string reason)
        {
            reason = Game.State.PendingTickets > 0 ? null : "NO TICKET WAITING";
            return reason == null;
        }

        public override void Interact(PlayerAvatar player)
        {
            if (Game.State.TryTakeTicket(out Order order))
            {
                Game.Notify($"ORDER #{order.Id} TAKEN");
                Game.NotifyOrderTaken(order, player);
            }
        }
    }
}
