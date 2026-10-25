namespace BurgerCoop.MiniGames
{
    public enum MiniGameType
    {
        None = 0,
        Bun = 1,
        Patty = 2,
        Stack = 3,
        Dish = 4,
        Prep = 5,
    }

    // 메인씬에서 각 플레이어가 무엇을 하고 있는지 동기화하기 위한 상태값.
    public enum PlayerActivity
    {
        Idle = 0,
        Moving = 1,
        PlayingBun = 2,
        PlayingPatty = 3,
        PlayingStack = 4,
        Washing = 5,
        Serving = 6,
        Chopping = 7,
    }
}
