using System;

namespace BurgerCoop.MiniGames
{
    // 유니티 의존이 없는 순수 로직. Space를 누를 때마다 칼질 한 번이고,
    // pressesPerServing번마다 1인분이 다져진다. 정한 인분을 다 다지면 끝난다.
    public class PrepChopLogic
    {
        private readonly int servings;
        private readonly int pressesPerServing;

        public int Servings => servings;
        public int Presses { get; private set; }
        public int TotalPresses => servings * pressesPerServing;
        public bool IsFinished => Presses >= TotalPresses;
        public float Progress01 => TotalPresses <= 0 ? 1f : Math.Min((float)Presses / TotalPresses, 1f);

        // 지금까지 다 다진 인분 수 (중간에 나가면 이만큼만 인정된다)
        public int ServingsDone => pressesPerServing <= 0 ? servings : Math.Min(Presses / pressesPerServing, servings);

        public PrepChopLogic(int servings, int pressesPerServing)
        {
            this.servings = Math.Max(servings, 0);
            this.pressesPerServing = Math.Max(pressesPerServing, 1);
        }

        // 칼질 한 번. 이미 끝났으면 false
        public bool Press()
        {
            if (IsFinished) return false;
            Presses++;
            return true;
        }
    }
}
