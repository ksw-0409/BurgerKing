using BurgerCoop.MiniGames;

namespace BurgerCoop.Network
{
    public enum ResultTamperMode
    {
        None = 0,
        InflateClaim = 1,   // 기록은 그대로 두고 주장만 부풀린다 -> 호스트가 RESULT CORRECTED
        FakeBunTime = 2,    // 번의 누른 시각을 정중앙이 되는 늦은 시각으로 바꾼다 -> 시간 창 검사에서 RESULT REJECTED
    }

    // 발표에서 "조작한 결과를 호스트가 잡는다"를 보여 주기 위한 클라이언트 변조. 릴리스 빌드에서는 아무것도 하지 않는다.
    public static class ResultTamper
    {
        private const int MaxStars = 3;

        public static ResultTamperMode Next(ResultTamperMode mode) =>
            mode == ResultTamperMode.FakeBunTime ? ResultTamperMode.None : mode + 1;

        public static MiniGameResult Apply(ResultTamperMode mode, MiniGameResult result)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            switch (mode)
            {
                case ResultTamperMode.InflateClaim:
                    result.stars = MaxStars;
                    if (result.log is DishLog dish) result.value = dish.Plates;   // 설거지는 다 닦았다고 주장한다
                    break;
                case ResultTamperMode.FakeBunTime:
                    if (result.log is BunLog bun && BunCenterTime > 0f)
                    {
                        bun.PressTime = BunCenterTime;
                        result.stars = MaxStars;
                    }
                    break;
            }
#endif
            return result;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 마커가 정중앙(0.5)을 지나는 시각 중 제한 시간 직전의 것. 실제로 흐른 시간보다 늦어 시간 창 검사에 걸린다.
        // 마커는 0에서 출발해 속도 s로 왕복하므로 (k + 0.5) / s 초마다 정중앙을 지난다.
        private static float BunCenterTime
        {
            get
            {
                var game = Core.GameManager.Instance;
                var bun = game != null && game.BunPrefab != null ? game.BunPrefab.GetComponent<BunMiniGame>() : null;
                if (bun == null || bun.Settings == null || bun.Settings.markerSpeed <= 0f) return -1f;

                float speed = bun.Settings.markerSpeed;
                float limit = bun.Settings.timeLimit > 0f ? bun.Settings.timeLimit : 10f;
                int k = (int)(limit * speed - 0.5f);
                while (k > 0 && (k + 0.5f) / speed >= limit) k--;
                return (k + 0.5f) / speed;
            }
        }
#endif
    }
}
