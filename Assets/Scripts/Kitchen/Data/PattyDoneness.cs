namespace BurgerCoop.MiniGames
{
    // 패티 굽기 정도. 값이 곧 굽는 횟수(패티 미니게임 라운드 수)다.
    public enum PattyDoneness
    {
        Rare = 1,
        Medium = 2,
        WellDone = 3,
    }

    public static class PattyDonenessInfo
    {
        public static int Rounds(PattyDoneness doneness) => (int)doneness;

        public static string NameOf(PattyDoneness doneness)
        {
            switch (doneness)
            {
                case PattyDoneness.Rare: return "레어";
                case PattyDoneness.WellDone: return "웰던";
                default: return "미디엄";
            }
        }
    }
}
