using System;

namespace BurgerCoop.MiniGames
{
    // 패티: 호스트가 정한 시드와 주문의 굽기로 PattyGrillLogic을 만들고, 라운드마다 누른 시각까지 돌려 누른다.
    // 경계 오차를 봐주려고 시각을 조금 앞당긴 것과 늦춘 것도 함께 돌린다. 시드가 같아 성공 구간은 셋 다 같다.
    public class PattyVerifier : IMiniGameVerifier
    {
        private const float FullCircle = 360f;
        private const float BurnMargin = 1f;   // 누르지 않은 라운드는 한 바퀴보다 넉넉히 돌려 확실히 태운다

        private readonly float baseSpeed;
        private readonly float speedMultiplier;
        private readonly float zoneHalf;
        private readonly float perfectHalf;
        private readonly float minZoneStart;
        private readonly float endMargin;
        private readonly float tolerance;

        public PattyVerifier(float baseSpeed, float speedMultiplier, float zoneHalfWidth, float perfectHalfWidth,
                             float minZoneStartAngle, float endMargin, float tolerance)
        {
            this.baseSpeed = baseSpeed;
            this.speedMultiplier = speedMultiplier;
            zoneHalf = zoneHalfWidth;
            perfectHalf = perfectHalfWidth;
            minZoneStart = minZoneStartAngle;
            this.endMargin = endMargin;
            this.tolerance = Math.Max(tolerance, 0f);
        }

        public ReplayResult Replay(MiniGameLog log, VerifyContext context)
        {
            if (!(log is PattyLog patty)) return ReplayResult.Invalid("WRONG LOG");

            int rounds = context.PattyRounds;
            if (rounds <= 0 || patty.PressTimes.Count != rounds) return ReplayResult.Invalid("WRONG ROUND COUNT");

            var early = NewLogic(rounds, context.Seed);
            var exact = NewLogic(rounds, context.Seed);
            var late = NewLogic(rounds, context.Seed);
            int sureSuccesses = 0, exactSuccesses = 0, possibleSuccesses = 0;
            float play = 0f;

            for (int i = 0; i < rounds; i++)
            {
                early.BeginRound();
                exact.BeginRound();
                late.BeginRound();
                float fullTurn = FullCircle / exact.CurrentSpeed;
                float t = patty.PressTimes[i];

                if (t == MiniGameLog.NoPress)
                {
                    early.Tick(fullTurn + BurnMargin);
                    exact.Tick(fullTurn + BurnMargin);
                    late.Tick(fullTurn + BurnMargin);
                    play += fullTurn;
                    continue;
                }
                // 한 바퀴를 돌면 바늘이 멈추고 타므로 그보다 늦게 누를 수 없다
                if (!VerifyMath.IsFinite(t) || t < 0f || t > fullTurn + tolerance)
                    return ReplayResult.Invalid("PRESS TIME OUT OF RANGE");

                bool a = PressAt(early, Math.Max(0f, t - tolerance));
                bool b = PressAt(exact, t);
                bool c = PressAt(late, t + tolerance);
                if (a && b && c) sureSuccesses++;
                if (b) exactSuccesses++;
                if (a || b || c) possibleSuccesses++;
                play += t;
            }

            int stars = PattyGrillLogic.StarsFor(exactSuccesses, rounds);
            int claimed = context.ClaimedStars;
            if (claimed >= PattyGrillLogic.StarsFor(sureSuccesses, rounds) &&
                claimed <= PattyGrillLogic.StarsFor(possibleSuccesses, rounds))
                stars = claimed;
            return ReplayResult.Ok(stars, 0, play, rounds);
        }

        private PattyGrillLogic NewLogic(int rounds, int seed) =>
            new PattyGrillLogic(rounds, baseSpeed, speedMultiplier, zoneHalf, perfectHalf, minZoneStart, endMargin, seed);

        private static bool PressAt(PattyGrillLogic logic, float time)
        {
            logic.Tick(time);
            var outcome = logic.Press();
            return outcome == PattyRoundOutcome.Success || outcome == PattyRoundOutcome.Perfect;
        }
    }
}
