using BurgerCoop.Core;

namespace BurgerCoop.Kitchen
{
    // 6) 메뉴 나가기: 완성된 주문을 내보내 돈을 번다 (미니게임 없음). 접시는 더러워져 돌아온다.
    public class ServeStation : Station
    {
        public override bool CanInteract(PlayerAvatar player, out string reason)
        {
            reason = Game.State.AnyReadyToServe() ? null : "NOTHING READY TO SERVE";
            return reason == null;
        }

        public override void Interact(PlayerAvatar player)
        {
            // 결과 문구는 GameManager가 Served 이벤트로 알리고, 계산서는 ServedBy로 띄운다
            if (Game.State.TryServe(out ServeResult result)) Game.NotifyServed(result, player);
        }
    }
}
