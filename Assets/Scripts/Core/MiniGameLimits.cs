namespace BurgerCoop.Core
{
    // 미니게임을 열고 결과를 받기까지 걸려야 하는 최소 시간(초). 이보다 빨리 온 결과는 부정 클라이언트로 보고 버린다.
    // 사람이 낼 수 없는 수준만 걸러내려는 값이라 아주 짧게 둔다. 호스트는 왕복 지연까지 포함해 재므로 정상 플레이는 걸리지 않는다.
    // 기본값(모두 0)은 검사하지 않는다. 값은 KitchenSettings에 있다.
    public struct MiniGameLimits
    {
        public float BunSeconds;
        public float PattySeconds;
        public float StackSeconds;
        public float PrepSeconds;
        public float DishSecondsPerPlate;

        public double MinSecondsFor(StationId station, int plates)
        {
            switch (station)
            {
                case StationId.Bun: return BunSeconds;
                case StationId.Patty: return PattySeconds;
                case StationId.Stack: return StackSeconds;
                case StationId.Prep: return PrepSeconds;
                case StationId.Dish: return DishSecondsPerPlate * plates;
                default: return 0;
            }
        }
    }
}
