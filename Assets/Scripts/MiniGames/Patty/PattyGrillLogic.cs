using System;

namespace BurgerCoop.MiniGames
{
    public enum PattyRoundOutcome
    {
        Pending = 0,
        Raw = 1,       // 성공 구간 앞에서 누름 (설익음)
        Success = 2,
        Perfect = 3,
        Burnt = 4,     // 구간을 지나서 누르거나 한 바퀴 돌 때까지 입력 없음 (탐)
    }

    // 유니티 의존이 없는 순수 로직. 같은 시드면 항상 같은 성공 구간이 나온다.
    public class PattyGrillLogic
    {
        private const float FullCircle = 360f;

        private readonly int rounds;
        private readonly float baseSpeed;
        private readonly float speedMultiplier;
        private readonly float zoneHalf;
        private readonly float perfectHalf;
        private readonly float minZoneStart;
        private readonly float endMargin;
        private readonly Random random;
        private readonly PattyRoundOutcome[] outcomes;
        private readonly float[] roundAccuracy;

        public int RoundIndex { get; private set; } = -1;
        public int Rounds => rounds;
        public float NeedleAngle { get; private set; }
        public float ZoneStart { get; private set; }
        public float ZoneEnd => ZoneStart + zoneHalf * 2f;
        public float ZoneCenter => ZoneStart + zoneHalf;
        public float PerfectHalfWidth => perfectHalf;
        public float GaugeAngle01 { get; private set; }    // 게이지 위치: 중앙 기준 방향 (0~1 → 0~360도)
        public float GaugeRadius01 { get; private set; }   // 게이지 위치: 중앙에서 떨어진 정도 (0~1)
        public float CurrentSpeed => baseSpeed * (float)Math.Pow(speedMultiplier, Math.Max(RoundIndex, 0));
        public bool IsRoundActive { get; private set; }
        public bool IsFinished { get; private set; }
        public PattyRoundOutcome LastOutcome { get; private set; }

        public PattyGrillLogic(int rounds, float baseSpeed, float speedMultiplier, float zoneHalfWidth,
                               float perfectHalfWidth, float minZoneStartAngle, float endMargin, int seed)
        {
            this.rounds = rounds;
            this.baseSpeed = baseSpeed;
            this.speedMultiplier = speedMultiplier;
            zoneHalf = zoneHalfWidth;
            perfectHalf = Math.Min(perfectHalfWidth, zoneHalfWidth);
            minZoneStart = minZoneStartAngle;
            this.endMargin = endMargin;
            random = new Random(seed);
            outcomes = new PattyRoundOutcome[rounds];
            roundAccuracy = new float[rounds];
        }

        public PattyRoundOutcome GetOutcome(int round) => outcomes[round];

        // 라운드 수와 상관없이 3점 만점으로 환산한다 (레어 1라운드 성공 = 3, 미디엄 1/2 성공 = 2)
        public int Stars
        {
            get
            {
                int count = 0;
                foreach (var o in outcomes)
                    if (o == PattyRoundOutcome.Success || o == PattyRoundOutcome.Perfect) count++;
                return StarsFor(count, rounds);
            }
        }

        // 성공한 라운드 수를 별로 바꾼다. 호스트의 재현 검증(PattyVerifier)도 같은 식을 쓴다.
        public static int StarsFor(int successes, int rounds) =>
            rounds > 0 ? (int)Math.Round(successes * 3.0 / rounds, MidpointRounding.AwayFromZero) : 0;

        public float Accuracy
        {
            get
            {
                float sum = 0f;
                foreach (var a in roundAccuracy) sum += a;
                return rounds > 0 ? sum / rounds : 0f;
            }
        }

        public MiniGameResult GetResult() => new MiniGameResult(MiniGameType.Patty, Stars, Accuracy);

        public void BeginRound()
        {
            if (IsFinished || IsRoundActive) return;

            RoundIndex++;
            NeedleAngle = 0f;
            LastOutcome = PattyRoundOutcome.Pending;

            float maxStart = FullCircle - zoneHalf * 2f - endMargin;
            float minStart = Math.Min(minZoneStart, maxStart);
            ZoneStart = minStart + (float)random.NextDouble() * (maxStart - minStart);

            // 게이지가 화면에 뜨는 위치도 시드로 정해서 두 클라이언트가 같은 위치를 보게 한다 (0~1)
            GaugeAngle01 = (float)random.NextDouble();
            GaugeRadius01 = (float)random.NextDouble();
            IsRoundActive = true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsRoundActive) return;

            NeedleAngle += CurrentSpeed * deltaTime;
            if (NeedleAngle >= FullCircle)
            {
                NeedleAngle = FullCircle;
                EndRound(PattyRoundOutcome.Burnt, 0f);
            }
        }

        public PattyRoundOutcome Press()
        {
            if (!IsRoundActive) return LastOutcome;

            if (NeedleAngle < ZoneStart)
            {
                EndRound(PattyRoundOutcome.Raw, 0f);
            }
            else if (NeedleAngle <= ZoneEnd)
            {
                float distance = Math.Abs(NeedleAngle - ZoneCenter);
                if (distance <= perfectHalf)
                {
                    EndRound(PattyRoundOutcome.Perfect, 1f);
                }
                else
                {
                    // 퍼펙트 가장자리 1.0 → 성공 구간 가장자리 0.5
                    float t = (distance - perfectHalf) / Math.Max(zoneHalf - perfectHalf, 0.0001f);
                    EndRound(PattyRoundOutcome.Success, 1f - 0.5f * Math.Min(t, 1f));
                }
            }
            else
            {
                EndRound(PattyRoundOutcome.Burnt, 0f);
            }
            return LastOutcome;
        }

        // 테스트/재현용
        public void SetNeedle(float angle) => NeedleAngle = Math.Max(0f, Math.Min(angle, FullCircle));

        private void EndRound(PattyRoundOutcome outcome, float accuracy)
        {
            IsRoundActive = false;
            LastOutcome = outcome;
            outcomes[RoundIndex] = outcome;
            roundAccuracy[RoundIndex] = accuracy;
            if (RoundIndex >= rounds - 1) IsFinished = true;
        }
    }
}
