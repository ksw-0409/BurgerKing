using System;

namespace BurgerCoop.Network
{
    // 위치 패킷 판정 결과
    public enum MoveVerdict
    {
        Accepted,
        OutOfArea,      // 주방 영역 밖
        TooFast,        // 흐른 시간 동안 갈 수 없는 거리
        ClockAhead,     // 상대 시계가 호스트 시계보다 빨리 간다
        ClockBackward,  // 보낸 시각이 앞 패킷보다 이르다
    }

    // 이동 검증에 쓰는 수치. KitchenSettings의 값을 담는다.
    public readonly struct MovementLimits
    {
        public readonly float MaxSpeed;
        public readonly float SpeedTolerance;
        public readonly float Slack;
        public readonly float ClockTolerance;
        public readonly float ClockRecovery;
        public readonly float MinX, MinY, MaxX, MaxY;

        public MovementLimits(float maxSpeed, float speedTolerance, float slack, float clockTolerance, float clockRecovery,
            float minX, float minY, float maxX, float maxY)
        {
            MaxSpeed = maxSpeed;
            SpeedTolerance = speedTolerance;
            Slack = slack;
            ClockTolerance = clockTolerance;
            ClockRecovery = clockRecovery;
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }
    }

    // 호스트가 비호스트의 위치 패킷(UDP)이 실제로 걸어서 갈 수 있는 위치인지 판정한다.
    // 통과한 마지막 위치만 기억하고, 거부한 패킷은 기준을 바꾸지 않는다.
    // 그래서 정상 플레이어가 한 번 거부되어도 다음 패킷에서 흐른 시간만큼 허용 거리가 늘어나 스스로 풀린다.
    //
    // 경과 시간은 상대가 적어 보낸 시각(sentAt)으로 잰다. 패킷이 몰려 도착하거나 유실되어도 실제 걸은 시간과 맞기 때문이다.
    // 대신 상대 시계가 호스트 시계보다 앞서 가지 않는지(시간을 부풀리지 않는지) 함께 확인한다.
    public sealed class MovementVerifier
    {
        private readonly MovementLimits limits;

        private double resetTime;
        // 속도를 넘어 더 움직인 거리를 갚을 여유. 패킷마다 새로 주면 전송이 잦을수록 빨리 달려도 통과하므로,
        // 최대 Slack까지 모아 두고 초당 Slack만큼 다시 채운다.
        private double slackBudget;
        private bool hasClock;
        private float lastSentAt;
        // 지금까지 본 "호스트 시각 - 상대 시각"의 기준. 지연이 튄 값은 시간이 지나며 내려온다.
        private double clockBase;
        private double clockBaseTime;

        // 마지막으로 통과한 위치. 상호작용 거리는 이 위치로 잰다.
        public float X { get; private set; }
        public float Y { get; private set; }

        public MovementVerifier(MovementLimits limits)
        {
            this.limits = limits;
        }

        // 호스트가 상대를 직접 놓았을 때(판 시작, 재접속) 기준을 새로 잡는다.
        // 재접속한 상대는 새 프로그램이라 시계 기준도 버린다.
        public void Reset(float x, float y, double now)
        {
            X = x;
            Y = y;
            resetTime = now;
            hasClock = false;
            slackBudget = limits.Slack;
        }

        public MoveVerdict Check(float x, float y, float sentAt, double now)
        {
            if (!InArea(x, y)) return MoveVerdict.OutOfArea;

            double elapsed;
            if (!hasClock)
            {
                // 놓은 뒤 첫 패킷: 상대 시계 기준이 아직 없으므로 호스트 시계로 흐른 시간만큼 허용한다.
                elapsed = now - resetTime;
            }
            else
            {
                if (sentAt < lastSentAt) return MoveVerdict.ClockBackward;
                if (ClockRunsAhead(sentAt, now)) return MoveVerdict.ClockAhead;
                elapsed = sentAt - lastSentAt;
            }

            elapsed = Math.Max(0.0, elapsed);
            double slack = Math.Min(limits.Slack, slackBudget + limits.Slack * elapsed);
            double excess = Excess(x, y, elapsed);
            if (excess > slack) return MoveVerdict.TooFast;

            slackBudget = slack - Math.Max(0.0, excess);
            Accept(x, y, sentAt, now);
            return MoveVerdict.Accepted;
        }

        private bool InArea(float x, float y) =>
            x >= limits.MinX && x <= limits.MaxX && y >= limits.MinY && y <= limits.MaxY;

        // 흐른 시간 동안 걸을 수 있는 거리보다 더 간 거리. 음수면 여유가 남은 것이다.
        private double Excess(float x, float y, double elapsed)
        {
            double dx = x - X, dy = y - Y;
            return Math.Sqrt(dx * dx + dy * dy) - limits.MaxSpeed * limits.SpeedTolerance * elapsed;
        }

        // 오프셋(호스트 시각 - 상대 시각)은 시계 차이와 전송 지연을 더한 값이라 정상이면 지연이 흔들리는 만큼만 바뀐다.
        // 상대 시계를 빨리 돌리면 오프셋이 계속 줄어든다. 기준보다 허용치 넘게 작아지면 시계가 앞선 것으로 본다.
        private bool ClockRunsAhead(float sentAt, double now)
        {
            DecayClockBase(now);
            return clockBase - (now - sentAt) > limits.ClockTolerance;
        }

        // 지연이 크게 튄 패킷이 기준이 되면 이후 정상 패킷이 모두 앞선 것처럼 보인다. 기준을 천천히 내려 풀어 준다.
        private void DecayClockBase(double now)
        {
            clockBase -= limits.ClockRecovery * (now - clockBaseTime);
            clockBaseTime = now;
        }

        private void Accept(float x, float y, float sentAt, double now)
        {
            double offset = now - sentAt;
            if (!hasClock)
            {
                clockBase = offset;
                clockBaseTime = now;
                hasClock = true;
            }
            else if (offset > clockBase)
            {
                clockBase = offset;
            }

            X = x;
            Y = y;
            lastSentAt = sentAt;
        }
    }

    // 짧은 시간에 위반이 몰릴 때만 알린다. 정상 플레이어도 지연이 튀면 가끔 한 번씩 거부되기 때문이다.
    public sealed class ViolationCounter
    {
        private readonly int limit;
        private readonly double window;
        private int count;
        private double windowStart;

        public ViolationCounter(int limit, double window)
        {
            this.limit = Math.Max(1, limit);
            this.window = window;
        }

        // 위반을 하나 센다. 기간 안의 위반이 한도에 닿으면 true를 돌려주고 다시 센다(경보를 한 번씩만 띄우게).
        public bool Record(double now)
        {
            if (count == 0 || now - windowStart > window)
            {
                count = 0;
                windowStart = now;
            }

            count++;
            if (count < limit) return false;
            count = 0;
            return true;
        }

        public void Clear() => count = 0;
    }
}
