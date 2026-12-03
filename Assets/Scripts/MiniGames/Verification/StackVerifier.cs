namespace BurgerCoop.MiniGames
{
    // 쌓기: 호스트가 아는 주문 레시피로 StackAssemblyLogic을 만들고 기록 순서대로 쌓는다.
    // 재료 사용 제한은 쌓기 프리팹의 슬롯 값(StackAssemblyView)을 그대로 받는다.
    public class StackVerifier : IMiniGameVerifier
    {
        private readonly float timeLimit;
        private readonly int maxDistance3, maxDistance2, maxDistance1;
        private readonly IngredientType[] slotTypes;
        private readonly int[] slotMaxUses;

        public StackVerifier(float timeLimit, int threeStarMaxDistance, int twoStarMaxDistance, int oneStarMaxDistance,
                             IngredientType[] slotTypes, int[] slotMaxUses)
        {
            this.timeLimit = timeLimit;
            maxDistance3 = threeStarMaxDistance;
            maxDistance2 = twoStarMaxDistance;
            maxDistance1 = oneStarMaxDistance;
            this.slotTypes = (IngredientType[])slotTypes.Clone();
            this.slotMaxUses = (int[])slotMaxUses.Clone();
        }

        public ReplayResult Replay(MiniGameLog log, VerifyContext context)
        {
            if (!(log is StackLog stack)) return ReplayResult.Invalid("WRONG LOG");
            if (context.Recipe == null) return ReplayResult.Invalid("NO RECIPE");

            var recipe = new IngredientType[context.Recipe.Count];
            for (int i = 0; i < recipe.Length; i++) recipe[i] = context.Recipe[i];
            var logic = new StackAssemblyLogic(recipe, timeLimit, maxDistance3, maxDistance2, maxDistance1);
            for (int i = 0; i < slotTypes.Length; i++) logic.SetUseLimit(slotTypes[i], slotMaxUses[i]);

            float last = 0f;
            foreach (var push in stack.Pushes)
            {
                if (logic.IsFinished) return ReplayResult.Invalid("PUSH AFTER FINISH");
                if (!VerifyMath.IsFinite(push.Time) || push.Time < last) return ReplayResult.Invalid("PUSH TIMES OUT OF ORDER");
                if (timeLimit > 0f && push.Time >= timeLimit) return ReplayResult.Invalid("PUSH AFTER TIME LIMIT");
                if (!IsSlot(push.Type)) return ReplayResult.Invalid("UNKNOWN INGREDIENT");
                if (!logic.Push(push.Type)) return ReplayResult.Invalid("INGREDIENT USED UP");
                last = push.Time;
            }

            // 끝나는 길은 셋이다: 윗빵을 덮음, 시간 초과, 쓸 재료가 하나도 안 남음
            float play;
            if (logic.Covered)
            {
                if (stack.TimedOut) return ReplayResult.Invalid("COVERED AND TIMED OUT");
                play = last;
            }
            else if (stack.TimedOut)
            {
                if (timeLimit <= 0f) return ReplayResult.Invalid("NO TIME LIMIT");
                play = timeLimit;
            }
            else if (AnyIngredientLeft(logic))
            {
                return ReplayResult.Invalid("STACK NOT FINISHED");
            }
            else
            {
                play = last;
            }
            return ReplayResult.Ok(logic.Stars, 0, play);
        }

        private bool IsSlot(IngredientType type)
        {
            foreach (var slot in slotTypes)
                if (slot == type) return true;
            return false;
        }

        // StackMiniGame.AnyIngredientLeft와 같은 판단
        private bool AnyIngredientLeft(StackAssemblyLogic logic)
        {
            foreach (var slot in slotTypes)
                if (logic.IsAvailable(slot)) return true;
            return false;
        }
    }
}
