using System;

namespace BurgerCoop.MiniGames
{
    // 번: 마커 위치는 시간의 함수라, 누른 시각으로 새 BunGaugeLogic을 돌리면 같은 별이 나온다.
    public class BunVerifier : IMiniGameVerifier
    {
        private readonly float speed;
        private readonly float three, two, one;
        private readonly float timeLimit;
        private readonly float tolerance;

        // tolerance: 클라이언트는 프레임마다, 호스트는 한 번에 Tick해서 생기는 부동소수점 차이를 이 시간만큼 봐준다
        public BunVerifier(float speed, float threeStarHalfWidth, float twoStarHalfWidth, float oneStarHalfWidth,
                           float timeLimit, float tolerance)
        {
            this.speed = speed;
            three = threeStarHalfWidth;
            two = twoStarHalfWidth;
            one = oneStarHalfWidth;
            this.timeLimit = timeLimit;
            this.tolerance = Math.Max(tolerance, 0f);
        }

        public ReplayResult Replay(MiniGameLog log, VerifyContext context)
        {
            if (!(log is BunLog bun)) return ReplayResult.Invalid("WRONG LOG");

            float t = bun.PressTime;
            if (t == MiniGameLog.NoPress)
            {
                // 제한 시간이 없으면 누르지 않고 끝날 수 없다
                return timeLimit > 0f ? ReplayResult.Ok(0, 0, timeLimit) : ReplayResult.Invalid("NO PRESS");
            }
            if (!VerifyMath.IsFinite(t) || t < 0f || (timeLimit > 0f && t >= timeLimit))
                return ReplayResult.Invalid("PRESS TIME OUT OF RANGE");

            int stars = StarsAt(t);
            int claimed = context.ClaimedStars;
            if (stars != claimed && (StarsAt(Math.Max(0f, t - tolerance)) == claimed || StarsAt(t + tolerance) == claimed))
                stars = claimed;
            return ReplayResult.Ok(stars, 0, t);
        }

        // 제한 시간 검사는 위에서 했으므로 재현용 Logic은 제한 시간 없이 만든다
        private int StarsAt(float time)
        {
            var logic = new BunGaugeLogic(speed, three, two, one);
            logic.Tick(time);
            return logic.Press().stars;
        }
    }
}
