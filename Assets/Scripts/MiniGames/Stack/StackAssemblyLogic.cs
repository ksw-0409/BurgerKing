using System;
using System.Collections.Generic;

namespace BurgerCoop.MiniGames
{
    // 유니티 의존이 없는 순수 로직. 쌓은 재료와 레시피의 편집거리(Levenshtein)로 별을 정한다.
    // 틀린 재료도 막지 않고 전부 쌓이며, 쌓은 개수가 레시피 길이에 도달하거나 시간이 다 되면 끝난다.
    public class StackAssemblyLogic
    {
        private readonly IngredientType[] recipe;
        private readonly List<IngredientType> stack = new List<IngredientType>();
        private readonly Dictionary<IngredientType, int> useLimits = new Dictionary<IngredientType, int>();
        private readonly float timeLimit;
        private readonly int maxDistance3, maxDistance2, maxDistance1;
        private float elapsed;

        public IReadOnlyList<IngredientType> Recipe => recipe;
        public IReadOnlyList<IngredientType> Stack => stack;
        public int Count => stack.Count;
        public bool IsFinished { get; private set; }
        public bool TimedOut { get; private set; }
        public float TimeRemaining01 => timeLimit <= 0f ? 1f : Math.Max(0f, 1f - elapsed / timeLimit);

        public StackAssemblyLogic(IList<IngredientType> recipe, float timeLimit,
                                  int threeStarMaxDistance, int twoStarMaxDistance, int oneStarMaxDistance)
        {
            this.recipe = new IngredientType[recipe.Count];
            recipe.CopyTo(this.recipe, 0);
            this.timeLimit = timeLimit;
            maxDistance3 = threeStarMaxDistance;
            maxDistance2 = twoStarMaxDistance;
            maxDistance1 = oneStarMaxDistance;
        }

        // 재료별 사용 가능 횟수. 설정하지 않았거나 0 이하면 제한 없음.
        public void SetUseLimit(IngredientType type, int maxUses)
        {
            if (maxUses > 0) useLimits[type] = maxUses;
            else useLimits.Remove(type);
        }

        public int UsesOf(IngredientType type)
        {
            int count = 0;
            foreach (var s in stack) if (s == type) count++;
            return count;
        }

        public bool IsAvailable(IngredientType type) =>
            !useLimits.TryGetValue(type, out int limit) || UsesOf(type) < limit;

        // 끝났거나, 이미 가득 찼거나, 사용 횟수를 다 쓴 재료면 false
        public bool Push(IngredientType type)
        {
            if (IsFinished || !IsAvailable(type)) return false;

            stack.Add(type);
            if (stack.Count >= recipe.Length) IsFinished = true;
            return true;
        }

        // 쓸 수 있는 재료가 더 없을 때처럼, 시간 초과 없이 그 상태로 끝내야 할 때 쓴다.
        public void ForceFinish() => IsFinished = true;

        public void Tick(float deltaTime)
        {
            if (IsFinished) return;

            elapsed += deltaTime;
            if (timeLimit > 0f && elapsed >= timeLimit)
            {
                TimedOut = true;
                IsFinished = true;
            }
        }

        public bool IsMatchAt(int index) =>
            index >= 0 && index < stack.Count && index < recipe.Length && stack[index] == recipe[index];

        public int Distance => EditDistance(stack, recipe);

        public int Stars
        {
            get
            {
                int d = Distance;
                return d <= maxDistance3 ? 3
                     : d <= maxDistance2 ? 2
                     : d <= maxDistance1 ? 1
                     : 0;
            }
        }

        public float Accuracy
        {
            get
            {
                int longest = Math.Max(Math.Max(recipe.Length, stack.Count), 1);
                return Math.Max(0f, 1f - (float)Distance / longest);
            }
        }

        public MiniGameResult GetResult() => new MiniGameResult(MiniGameType.Stack, Stars, Accuracy);

        // 삽입/삭제/교체를 각각 1로 센다
        public static int EditDistance(IReadOnlyList<IngredientType> a, IReadOnlyList<IngredientType> b)
        {
            var d = new int[a.Count + 1, b.Count + 1];
            for (int i = 0; i <= a.Count; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Count; j++) d[0, j] = j;

            for (int i = 1; i <= a.Count; i++)
                for (int j = 1; j <= b.Count; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                }
            return d[a.Count, b.Count];
        }
    }
}
