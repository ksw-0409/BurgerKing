namespace BurgerCoop.Kitchen
{
    // 한 판에 번 골드로 가게 등급을 매긴다. 버거 등급과 같은 S~D 글자를 쓴다.
    public class MatchGradeRules
    {
        private readonly int minS, minA, minB, minC;

        public MatchGradeRules(int minGoldS, int minGoldA, int minGoldB, int minGoldC)
        {
            minS = minGoldS;
            minA = minGoldA;
            minB = minGoldB;
            minC = minGoldC;
        }

        public BurgerGrade GradeOf(int gold)
        {
            if (gold >= minS) return BurgerGrade.S;
            if (gold >= minA) return BurgerGrade.A;
            if (gold >= minB) return BurgerGrade.B;
            if (gold >= minC) return BurgerGrade.C;
            return BurgerGrade.D;
        }

        public static MatchGradeRules Default => new MatchGradeRules(300, 220, 150, 80);
    }
}
