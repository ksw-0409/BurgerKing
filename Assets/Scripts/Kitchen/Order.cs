using System.Collections.Generic;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Kitchen
{
    public enum OrderStep
    {
        Bun = 0,
        Patty = 1,
        Stack = 2,
    }

    // 주문 하나의 진행 상태. 유니티 의존이 없는 순수 데이터다.
    // 번과 패티는 서로 독립이고, 쌓기는 둘 다 끝나야 시작할 수 있다.
    public class Order
    {
        private const int StepCount = 3;
        public const int MaxStepStars = 3;   // 단계 하나에서 받을 수 있는 최대 별

        private readonly int[] stars = { -1, -1, -1 };          // -1 = 아직 안 함
        private readonly bool[] claimed = new bool[StepCount];  // 누군가 하는 중

        public int Id { get; }
        public RecipeInfo Info { get; }
        public IReadOnlyList<IngredientType> Recipe => Info.Ingredients;
        public bool PlateReserved { get; internal set; }         // 쌓기에 쓸 깨끗한 접시를 확보했는지
        public bool TrayReserved { get; internal set; }          // 쌓기대의 번, 야채, 패티를 이 주문의 쌓기에 가져갔는지

        public Order(int id, RecipeInfo info)
        {
            Id = id;
            Info = info;
        }

        public bool IsDone(OrderStep step) => stars[(int)step] >= 0;
        public bool IsClaimed(OrderStep step) => claimed[(int)step];
        public int StarsOf(OrderStep step) => stars[(int)step];
        public bool ReadyToServe => IsDone(OrderStep.Stack);

        public int TotalStars
        {
            get
            {
                int sum = 0;
                foreach (var s in stars) if (s > 0) sum += s;
                return sum;
            }
        }

        // 아직 안 했고, 아무도 안 하고 있으며, 선행 단계가 끝났는가 (접시 조건은 KitchenState가 본다)
        public bool CanStart(OrderStep step)
        {
            if (IsDone(step) || IsClaimed(step)) return false;
            if (step == OrderStep.Stack) return IsDone(OrderStep.Bun) && IsDone(OrderStep.Patty);
            return true;
        }

        internal void Claim(OrderStep step) => claimed[(int)step] = true;
        internal void Unclaim(OrderStep step) => claimed[(int)step] = false;

        internal void Complete(OrderStep step, int starCount)
        {
            claimed[(int)step] = false;
            stars[(int)step] = starCount < 0 ? 0 : (starCount > MaxStepStars ? MaxStepStars : starCount);
        }

        // 스냅샷을 만들고 복원할 때만 쓴다.
        internal int[] CopyStars() => (int[])stars.Clone();
        internal bool[] CopyClaimed() => (bool[])claimed.Clone();

        internal void Restore(int[] newStars, bool[] newClaimed, bool plateReserved, bool trayReserved)
        {
            for (int i = 0; i < StepCount; i++)
            {
                stars[i] = newStars[i];
                claimed[i] = newClaimed[i];
            }
            PlateReserved = plateReserved;
            TrayReserved = trayReserved;
        }
    }
}
