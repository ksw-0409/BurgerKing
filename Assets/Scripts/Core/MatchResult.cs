using System;
using System.Collections.Generic;
using BurgerCoop.Kitchen;

namespace BurgerCoop.Core
{
    // 끝난 판의 결과. 호스트가 만들어 클라이언트에 그대로 보내므로 양쪽 결과창이 같다. 유니티 의존이 없다.
    public class MatchResult
    {
        private static readonly int GradeCount = Enum.GetValues(typeof(BurgerGrade)).Length;

        private readonly ServeResult[] served;
        private readonly int[] gradeCounts = new int[GradeCount];

        public int Money { get; }
        public BurgerGrade ShopGrade { get; }
        public IReadOnlyList<ServeResult> Served => served;
        public int BurgerCount => served.Length;

        public MatchResult(int money, IReadOnlyList<ServeResult> servedBurgers, MatchGradeRules grades)
        {
            Money = money;
            ShopGrade = (grades ?? MatchGradeRules.Default).GradeOf(money);

            served = new ServeResult[servedBurgers?.Count ?? 0];
            for (int i = 0; i < served.Length; i++)
            {
                served[i] = servedBurgers[i];
                int grade = (int)served[i].Grade;
                if (grade >= 0 && grade < GradeCount) gradeCounts[grade]++;
            }
        }

        // 그 등급으로 만든 버거 수
        public int CountOf(BurgerGrade grade) => (int)grade < GradeCount ? gradeCounts[(int)grade] : 0;
    }
}
