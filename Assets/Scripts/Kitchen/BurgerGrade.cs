namespace BurgerCoop.Kitchen
{
    public enum BurgerGrade
    {
        D = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4,
    }

    // 별 합계(번+패티+쌓기, 0~9)로 등급과 가격을 계산한다.
    public class PricingRules
    {
        public int BasePrice { get; }
        public int PricePerStar { get; }
        private readonly int minS, minA, minB, minC;

        public PricingRules(int basePrice, int pricePerStar, int minStarsS, int minStarsA, int minStarsB, int minStarsC)
        {
            BasePrice = basePrice;
            PricePerStar = pricePerStar;
            minS = minStarsS;
            minA = minStarsA;
            minB = minStarsB;
            minC = minStarsC;
        }

        public BurgerGrade GradeOf(int totalStars)
        {
            if (totalStars >= minS) return BurgerGrade.S;
            if (totalStars >= minA) return BurgerGrade.A;
            if (totalStars >= minB) return BurgerGrade.B;
            if (totalStars >= minC) return BurgerGrade.C;
            return BurgerGrade.D;
        }

        public int PriceOf(int totalStars) => BasePrice + PricePerStar * (totalStars < 0 ? 0 : totalStars);

        public static PricingRules Default => new PricingRules(10, 3, 9, 7, 5, 3);
    }
}
