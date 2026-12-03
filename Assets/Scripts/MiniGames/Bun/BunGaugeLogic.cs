using System;

namespace BurgerCoop.MiniGames
{
    // 유니티 의존이 없는 순수 로직. 서버/EditMode 테스트에서도 그대로 재사용 가능.
    public class BunGaugeLogic
    {
        public const float Center = 0.5f;

        private readonly float speed;
        private readonly float three, two, one;
        private readonly float timeLimit;

        private float direction = 1f;
        private float elapsed;

        public float MarkerPosition { get; private set; }   // 0~1
        public float Elapsed => elapsed;   // Tick으로 들어온 시간의 합. 입력 기록(BunLog)에 쓴다
        public bool IsFinished { get; private set; }
        public MiniGameResult Result { get; private set; }

        public BunGaugeLogic(float speed, float threeStarHalfWidth, float twoStarHalfWidth,
                             float oneStarHalfWidth, float timeLimit = 0f)
        {
            this.speed = speed;
            three = threeStarHalfWidth;
            two = twoStarHalfWidth;
            one = oneStarHalfWidth;
            this.timeLimit = timeLimit;
        }

        public void Tick(float deltaTime)
        {
            if (IsFinished) return;

            elapsed += deltaTime;
            if (timeLimit > 0f && elapsed >= timeLimit)
            {
                Finish(0, 0f);
                return;
            }

            float pos = MarkerPosition + direction * speed * deltaTime;
            // 끝에 닿으면 반사 (큰 deltaTime에서도 범위를 벗어나지 않게 반복 처리)
            while (pos > 1f || pos < 0f)
            {
                if (pos > 1f) { pos = 2f - pos; direction = -1f; }
                else { pos = -pos; direction = 1f; }
            }
            MarkerPosition = pos;
        }

        public MiniGameResult Press()
        {
            if (IsFinished) return Result;

            float distance = Math.Abs(MarkerPosition - Center);
            int stars = distance <= three ? 3
                      : distance <= two ? 2
                      : distance <= one ? 1
                      : 0;
            float accuracy = Math.Max(0f, 1f - distance / Center);
            Finish(stars, accuracy);
            return Result;
        }

        private void Finish(int stars, float accuracy)
        {
            IsFinished = true;
            Result = new MiniGameResult(MiniGameType.Bun, stars, accuracy);
        }

        // 테스트/재현용
        public void SetMarker(float position) => MarkerPosition = Math.Clamp(position, 0f, 1f);
    }
}
