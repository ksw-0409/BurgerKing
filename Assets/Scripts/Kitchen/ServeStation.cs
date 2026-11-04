using BurgerCoop.Core;

namespace BurgerCoop.Kitchen
{
    // 6) 메뉴 나가기: 완성된 주문을 내보내 돈을 번다 (미니게임 없음). 접시는 더러워져 돌아온다.
    public class ServeStation : Station
    {
        public override StationId Id => StationId.Serve;

        // 결과 문구는 양쪽 모두에게 따로 알리고, 계산서는 서빙한 사람에게만 띄운다.
        protected override void OnAccepted(PlayerAvatar player, InteractOutcome outcome)
        {
            if (outcome.HasServe) Game.NotifyServed(outcome.Serve, player);
        }
    }
}
