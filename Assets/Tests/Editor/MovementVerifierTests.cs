using BurgerCoop.Network;
using NUnit.Framework;

namespace BurgerCoop.Tests
{
    // 호스트가 비호스트의 위치 패킷이 걸어서 갈 수 있는 위치인지 판정하는지 확인한다.
    public class MovementVerifierTests
    {
        // 기본 에셋과 같은 값
        private const float Speed = 6.5f;
        private const float Tolerance = 1.25f;
        private const float Slack = 0.5f;
        private const float ClockTolerance = 1f;
        private const float ClockRecovery = 0.1f;
        private const float Interval = 0.05f;   // 위치 전송 간격

        // 걷는 속도로 한 번 보낼 때 가는 거리
        private const float Step = Speed * Interval;

        // 상대 시계는 호스트 시계보다 100초 앞서 켜졌다고 둔다. 시계 차이 자체는 문제가 아니다.
        private const float ClockDifference = 100f;
        private const double Latency = 0.03;

        private static MovementVerifier New(float x = 0f, float y = 0f, double now = 0.0)
        {
            var verifier = new MovementVerifier(new MovementLimits(Speed, Tolerance, Slack, ClockTolerance, ClockRecovery,
                -10f, -5.625f, 10f, 5.625f));
            verifier.Reset(x, y, now);
            return verifier;
        }

        // sentAt은 상대 시계, now는 호스트 시계다. 기본은 일정한 지연으로 도착한다.
        private static MoveVerdict Send(MovementVerifier v, float x, float y, float clientTime, double extraDelay = 0.0) =>
            v.Check(x, y, clientTime + ClockDifference, clientTime + Latency + extraDelay);

        // --- 정상 이동 ---

        [Test]
        public void WalkingAtFullSpeedIsAccepted()
        {
            // 대각선으로 거의 최고 속도(0.99배)로 걷는다
            var v = New(-9f, -5f);
            for (int i = 1; i <= 40; i++)
                Assert.AreEqual(MoveVerdict.Accepted, Send(v, -9f + Step * i * 0.85f, -5f + Step * i * 0.5f, Interval * i), $"packet {i}");
        }

        [Test]
        public void StandingStillIsAccepted()
        {
            var v = New(1f, 1f);
            for (int i = 1; i <= 20; i++) Assert.AreEqual(MoveVerdict.Accepted, Send(v, 1f, 1f, Interval * i));
        }

        // 패킷이 늦게 몰려 도착해도 보낸 시각으로 재므로 통과한다.
        [Test]
        public void BunchedPacketsAreAccepted()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, Step, 0f, Interval));
            // 다음 6개가 0.3초 늦게 한꺼번에 도착
            for (int i = 2; i <= 7; i++)
                Assert.AreEqual(MoveVerdict.Accepted, v.Check(Step * i, 0f, Interval * i + ClockDifference, 7 * Interval + 0.3 + Latency), $"packet {i}");
        }

        // 중간 패킷이 유실되어도 그동안 걸은 거리는 통과한다.
        [Test]
        public void LostPacketsDoNotBlockWalking()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, Step, 0f, Interval));
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, Step * 30, 0f, Interval * 30));   // 1.5초 동안 유실
        }

        // 놓은 뒤 첫 패킷은 호스트 시계로 흐른 시간만큼 허용한다.
        [Test]
        public void FirstPacketUsesHostTimeSinceReset()
        {
            var v = New(4f, 0f, now: 10.0);
            Assert.AreEqual(MoveVerdict.TooFast, v.Check(-4f, 0f, 1f, 10.1));
            Assert.AreEqual(MoveVerdict.Accepted, v.Check(1f, 0f, 1f, 10.5));
        }

        // --- 조작 ---

        [Test]
        public void TeleportIsRejectedAndPositionStays()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, Step, 0f, Interval));
            Assert.AreEqual(MoveVerdict.TooFast, Send(v, 8f, 0f, Interval * 2));
            Assert.AreEqual(Step, v.X, 1e-5);
            Assert.AreEqual(0f, v.Y, 1e-5);
        }

        // 계속 빨리 달리면 모아 둔 여유를 다 쓴 뒤 거부된다.
        [Test]
        public void SustainedDoubleSpeedIsRejected()
        {
            var v = New(-9f, 0f);
            bool rejected = false;
            float x = -9f;
            for (int i = 1; i <= 40 && !rejected; i++)
            {
                x += Step * 2f;
                rejected = Send(v, x, 0f, Interval * i) == MoveVerdict.TooFast;
            }
            Assert.IsTrue(rejected);
        }

        // 거부된 뒤에도 정상으로 걸으면 흐른 시간만큼 허용 거리가 늘어 다시 통과한다.
        [Test]
        public void RecoversAfterRejection()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, 0f, 0f, Interval));
            Assert.AreEqual(MoveVerdict.TooFast, Send(v, 1.5f, 0f, Interval * 2));
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, 1.5f, 0f, Interval * 5));
        }

        [Test]
        public void OutsideTheKitchenIsRejected()
        {
            var v = New(9.9f, 0f);
            Assert.AreEqual(MoveVerdict.OutOfArea, Send(v, 10.1f, 0f, Interval));
            Assert.AreEqual(MoveVerdict.OutOfArea, Send(v, 9.9f, -6f, Interval * 2));
        }

        [Test]
        public void BackwardClockIsRejected()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, 0f, 0f, 1f));
            Assert.AreEqual(MoveVerdict.ClockBackward, Send(v, 0f, 0f, 0.5f));
        }

        // 보낸 시각을 부풀려 허용 거리를 늘리면 호스트 시계보다 앞서게 되어 거부된다.
        [Test]
        public void ClockJumpForwardIsRejected()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, 0f, 0f, Interval));
            Assert.AreEqual(MoveVerdict.ClockAhead, v.Check(9f, 0f, 2f + ClockDifference, Interval * 2 + Latency));
        }

        // 시계를 1.5배로 돌리면 앞선 시간이 쌓여 거부된다.
        [Test]
        public void FastClockIsRejected()
        {
            var v = New();
            bool ahead = false;
            for (int i = 1; i <= 200 && !ahead; i++)
            {
                double hostTime = Interval * i + Latency;
                float clientTime = Interval * i * 1.5f + ClockDifference;
                ahead = v.Check(0f, 0f, clientTime, hostTime) == MoveVerdict.ClockAhead;
            }
            Assert.IsTrue(ahead);
        }

        // 기준이 된 패킷의 지연이 크게 튀었어도, 기준이 천천히 내려와 정상 패킷이 다시 통과한다.
        [Test]
        public void DelaySpikeOnFirstPacketRecovers()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, 0f, 0f, Interval, extraDelay: 1.5));
            // 첫 패킷이 도착한 뒤에 보낸 패킷은 평소 지연으로 온다. 첫 패킷보다 1.5초 앞선 것처럼 보인다.
            Assert.AreEqual(MoveVerdict.ClockAhead, Send(v, 0f, 0f, Interval * 32));

            MoveVerdict last = MoveVerdict.ClockAhead;
            for (int i = 33; i <= 400 && last != MoveVerdict.Accepted; i++) last = Send(v, 0f, 0f, Interval * i);
            Assert.AreEqual(MoveVerdict.Accepted, last);
        }

        [Test]
        public void ResetMovesTheBaseline()
        {
            var v = New();
            Assert.AreEqual(MoveVerdict.Accepted, Send(v, 0f, 0f, Interval));
            v.Reset(8f, 3f, 5.0);
            Assert.AreEqual(8f, v.X);
            // 재접속한 상대는 새 프로그램이라 시계가 처음부터 다시 간다
            Assert.AreEqual(MoveVerdict.Accepted, v.Check(8f, 3f, 0.1f, 5.2));
        }

        // --- 위반 횟수 ---

        [Test]
        public void ViolationsAlertOnlyWhenBunched()
        {
            var counter = new ViolationCounter(3, 2.0);
            Assert.IsFalse(counter.Record(0.0));
            Assert.IsFalse(counter.Record(0.5));
            Assert.IsTrue(counter.Record(1.0));
            // 알린 뒤에는 다시 센다
            Assert.IsFalse(counter.Record(1.1));
        }

        [Test]
        public void SpreadOutViolationsDoNotAlert()
        {
            var counter = new ViolationCounter(3, 2.0);
            for (int i = 0; i < 10; i++) Assert.IsFalse(counter.Record(i * 1.5));
        }
    }
}
