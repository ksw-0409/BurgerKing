using BurgerCoop.Core;

namespace BurgerCoop.Kitchen
{
    // 6) 메뉴 나가기: 완성한 버거를 들고 와서 내보내 돈을 번다 (미니게임 없음). 접시는 더러워져 돌아온다.
    public class ServeStation : Station, IItemDestination
    {
        public override StationId Id => StationId.Serve;

        public bool IsRelay => false;

        public bool Accepts(CarryItem held) => held == CarryItem.Burger;

        protected override string PlayerReason(PlayerAvatar player) =>
            player.Held == CarryItem.Burger ? null : "NEED A BURGER - TAKE IT FROM THE STACK";

        // 결과 문구는 양쪽 모두에게 따로 알리고, 계산서는 서빙한 사람에게만 띄운다.
        protected override void OnAccepted(PlayerAvatar player, InteractOutcome outcome)
        {
            player.SetHeld(CarryItem.None);
            if (outcome.HasServe) Game.NotifyServed(outcome.Serve, player);
        }
    }
}
