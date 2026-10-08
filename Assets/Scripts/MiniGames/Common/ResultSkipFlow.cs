namespace BurgerCoop.MiniGames
{
    // 별 결과 화면의 진행 규칙. 유니티 의존이 없어서 입력/시간만 넣어 검증할 수 있다.
    //
    //  Animating : 별이 하나씩 뜨는 중. Space를 누르면 연출을 건너뛰고 바로 최종 별 개수를 보여준다.
    //  Showing   : 최종 별 개수가 떠 있는 상태. 입력과 상관없이 유지 시간이 지나면 자동으로 닫힌다.
    //  Closed    : 끝.
    public class ResultSkipFlow
    {
        public enum Phase
        {
            Animating = 0,
            Showing = 1,
            Closed = 2,
        }

        private readonly float holdSeconds;
        private readonly float skipGuardSeconds;
        private float elapsed;
        private float showElapsed;

        public Phase Current { get; private set; } = Phase.Animating;

        // 이번 Tick에서 연출을 건너뛰기로 한 순간이면 true. 호출한 쪽이 연출을 멈추고 최종 별을 즉시 보여준다.
        public bool JustSkipped { get; private set; }

        // holdSeconds: 최종 별을 보여준 뒤 자동으로 닫히기까지의 시간 (건너뛴 경우에도 똑같이 적용)
        // skipGuardSeconds: 연출이 시작된 직후 이 시간 동안은 건너뛰기를 받지 않는다 (게임을 끝낸 입력이 겹치는 것 방지)
        public ResultSkipFlow(float holdSeconds, float skipGuardSeconds = 0.2f)
        {
            this.holdSeconds = holdSeconds < 0f ? 0f : holdSeconds;
            this.skipGuardSeconds = skipGuardSeconds < 0f ? 0f : skipGuardSeconds;
        }

        // spacePressed: 이번 프레임에 Space를 새로 눌렀는지, animationFinished: 별 연출이 저절로 끝났는지
        public void Tick(float deltaTime, bool spacePressed, bool animationFinished)
        {
            JustSkipped = false;

            switch (Current)
            {
                case Phase.Animating:
                    elapsed += deltaTime;
                    if (animationFinished)
                    {
                        // 저절로 끝난 프레임의 입력은 쓰지 않는다 (같은 입력이 닫기까지 이어지는 것 방지)
                        Current = Phase.Showing;
                        showElapsed = 0f;
                    }
                    else if (spacePressed && elapsed >= skipGuardSeconds)
                    {
                        Current = Phase.Showing;
                        showElapsed = 0f;
                        JustSkipped = true;
                    }
                    break;

                case Phase.Showing:
                    // 입력은 보지 않는다: 최종 별을 유지 시간만큼 보여준 뒤 자동으로 닫힌다
                    showElapsed += deltaTime;
                    if (showElapsed >= holdSeconds) Current = Phase.Closed;
                    break;
            }
        }
    }
}
