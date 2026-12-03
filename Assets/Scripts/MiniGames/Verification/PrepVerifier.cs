using System;

namespace BurgerCoop.MiniGames
{
    // 재료 손질: 칼질 횟수만 센다. 시각이 늘어나는지, 사람 손으로 가능한 간격인지 본다.
    public class PrepVerifier : IMiniGameVerifier
    {
        private readonly int pressesPerServing;
        private readonly float minInterval;

        public PrepVerifier(int pressesPerServing, float minChopInterval)
        {
            this.pressesPerServing = Math.Max(pressesPerServing, 1);   // PrepChopLogic과 같은 하한
            minInterval = Math.Max(minChopInterval, 0f);
        }

        public ReplayResult Replay(MiniGameLog log, VerifyContext context)
        {
            if (!(log is PrepLog prep)) return ReplayResult.Invalid("WRONG LOG");
            if (prep.PressTimes.Count != pressesPerServing) return ReplayResult.Invalid("WRONG CHOP COUNT");

            float last = 0f;
            for (int i = 0; i < prep.PressTimes.Count; i++)
            {
                float t = prep.PressTimes[i];
                if (!VerifyMath.IsFinite(t) || t < last) return ReplayResult.Invalid("CHOP TIMES OUT OF ORDER");
                if (i > 0 && t - last < minInterval) return ReplayResult.Invalid("CHOPPED TOO FAST");
                last = t;
            }
            // 다 다졌으면 세션을 열 때 정한 인분이 결과다
            return ReplayResult.Ok(0, context.Amount, last);
        }
    }
}
