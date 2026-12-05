using System;

namespace BurgerCoop.MiniGames
{
    // 설거지: 총 작업량은 접시 수 x workPerPlate로 슬롯 수와 무관하게 같다.
    // 구간마다 인정 거리가 프레임 수 x maxStep을 넘지 않는지, 프레임 수가 최대 FPS를 넘지 않는지 보고 닦은 접시 수를 센다.
    public class DishVerifier : IMiniGameVerifier
    {
        private const float CountEpsilon = 1e-4f;   // 거리를 프레임마다 더한 float 오차를 접시 1장 비율로 봐준다
        private const float TimeEpsilon = 1e-3f;

        private readonly float workPerPlate;
        private readonly float maxStep;
        private readonly int maxFramesPerBucket;
        private readonly int maxPlates;

        public DishVerifier(float workPerPlate, float maxStepPerFrame, float maxFramesPerSecond, int maxPlates)
        {
            this.workPerPlate = Math.Max(workPerPlate, 1f);   // DishWashLogic과 같은 하한
            maxStep = Math.Max(maxStepPerFrame, 0f);
            // 구간 경계에 걸친 프레임 하나를 더 봐준다
            maxFramesPerBucket = (int)Math.Ceiling(DishLog.BucketSeconds * maxFramesPerSecond) + 1;
            this.maxPlates = maxPlates;
        }

        public ReplayResult Replay(MiniGameLog log, VerifyContext context)
        {
            if (!(log is DishLog dish)) return ReplayResult.Broken("WRONG LOG");
            if (dish.Plates <= 0 || dish.Plates > maxPlates) return ReplayResult.Invalid("PLATE COUNT OUT OF RANGE");
            // 닦을 접시 수는 호스트가 손에서 가져간 수다. 다르게 적은 기록은 접시를 만들어 내려는 것이다
            if (context.Amount > 0 && dish.Plates != context.Amount) return ReplayResult.Invalid("PLATE COUNT MISMATCH");
            if (!VerifyMath.IsFinite(dish.PlaySeconds) || dish.PlaySeconds < 0f) return ReplayResult.Invalid("BAD PLAY TIME");
            if (dish.Frames.Count != dish.Distances.Count) return ReplayResult.Broken("BROKEN LOG");
            if ((dish.Frames.Count - 1) * DishLog.BucketSeconds > dish.PlaySeconds + TimeEpsilon)
                return ReplayResult.Invalid("SCRUBBED AFTER PLAY TIME");

            double total = 0;
            for (int i = 0; i < dish.Frames.Count; i++)
            {
                int frames = dish.Frames[i];
                float distance = dish.Distances[i];
                if (frames < 0 || frames > maxFramesPerBucket) return ReplayResult.Invalid("TOO MANY FRAMES");
                if (!VerifyMath.IsFinite(distance) || distance < 0f) return ReplayResult.Invalid("BAD DISTANCE");
                if (distance > frames * maxStep * (1f + CountEpsilon) + TimeEpsilon) return ReplayResult.Invalid("SCRUBBED TOO FAST");
                total += distance;
            }

            double plates = total / workPerPlate;
            int cleaned = Cleaned(plates, 0f, dish.Plates);
            int claimed = context.ClaimedValue;
            if (cleaned != claimed && claimed >= Cleaned(plates, -CountEpsilon, dish.Plates) &&
                claimed <= Cleaned(plates, CountEpsilon, dish.Plates))
                cleaned = claimed;
            return ReplayResult.Ok(0, cleaned, dish.PlaySeconds);
        }

        private static int Cleaned(double plates, float offset, int maxPlates) =>
            (int)Math.Max(0, Math.Min(Math.Floor(plates + offset), maxPlates));
    }
}
