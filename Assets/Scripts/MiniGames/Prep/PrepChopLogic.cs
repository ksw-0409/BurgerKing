using System;

namespace BurgerCoop.MiniGames
{
    // 유니티 의존이 없는 순수 로직. Space를 누를 때마다 칼질 한 번이고,
    // 야채 하나(1인분)를 pressesPerServing번 내리치면 다 다져져 끝난다.
    public class PrepChopLogic
    {
        private readonly int totalPresses;

        public int Presses { get; private set; }
        public int TotalPresses => totalPresses;
        public bool IsFinished => Presses >= totalPresses;
        public float Progress01 => Math.Min((float)Presses / totalPresses, 1f);

        public PrepChopLogic(int pressesPerServing)
        {
            totalPresses = Math.Max(pressesPerServing, 1);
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
