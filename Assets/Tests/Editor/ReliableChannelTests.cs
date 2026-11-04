using System;
using System.Collections.Generic;
using System.Text;
using BurgerCoop.Network;
using NUnit.Framework;

namespace BurgerCoop.Tests
{
    public class ReliableChannelTests
    {
        // 유실, 중복, 순서 뒤바뀜을 일으키는 가짜 네트워크로 두 연결을 잇는다.
        private class FakeNetwork
        {
            private readonly Random random;
            private readonly double loss;
            private readonly double duplicate;
            private readonly List<(NetConnection to, byte[] data)> inFlight = new List<(NetConnection, byte[])>();

            public NetConnection A { get; }
            public NetConnection B { get; }
            public double Now { get; private set; }

            public FakeNetwork(int seed, double loss, double duplicate)
            {
                random = new Random(seed);
                this.loss = loss;
                this.duplicate = duplicate;
                NetConnection a = null, b = null;
                a = new NetConnection(data => Enqueue(() => b, data), 0);
                b = new NetConnection(data => Enqueue(() => a, data), 0);
                A = a;
                B = b;
            }

            private void Enqueue(Func<NetConnection> to, byte[] data)
            {
                if (random.NextDouble() < loss) return;
                inFlight.Add((to(), data));
                if (random.NextDouble() < duplicate) inFlight.Add((to(), data));
            }

            public void Step(double seconds)
            {
                Now += seconds;
                A.Update(Now);
                B.Update(Now);

                // 무작위 순서로 배달하므로 순서 뒤바뀜이 생긴다.
                while (inFlight.Count > 0)
                {
                    int i = random.Next(inFlight.Count);
                    var (to, data) = inFlight[i];
                    inFlight.RemoveAt(i);
                    Assert.IsTrue(PacketHeader.TryRead(data, data.Length, out var header));
                    to.Receive(header, data, data.Length, Now);
                }
            }
        }

        private static byte[] Message(int i) => Encoding.UTF8.GetBytes("m" + i);

        [TestCase(1, 0.0, 0.0)]
        [TestCase(2, 0.3, 0.0)]
        [TestCase(3, 0.3, 0.3)]
        [TestCase(4, 0.6, 0.1)]
        public void AllMessagesArriveOnceInOrder(int seed, double loss, double duplicate)
        {
            const int count = 200;
            var net = new FakeNetwork(seed, loss, duplicate);
            var received = new List<string>();
            net.B.ReliableReceived += payload => received.Add(Encoding.UTF8.GetString(payload));

            for (int i = 0; i < count; i++) Assert.IsTrue(net.A.SendReliable(Message(i)));

            for (int step = 0; step < 5000 && (received.Count < count || net.A.PendingReliable > 0); step++)
                net.Step(0.05);

            Assert.AreEqual(count, received.Count);
            for (int i = 0; i < count; i++) Assert.AreEqual("m" + i, received[i]);
            Assert.AreEqual(0, net.A.PendingReliable);
        }

        [Test]
        public void BothDirectionsWorkAtTheSameTime()
        {
            const int count = 100;
            var net = new FakeNetwork(5, 0.3, 0.1);
            var atA = new List<string>();
            var atB = new List<string>();
            net.A.ReliableReceived += p => atA.Add(Encoding.UTF8.GetString(p));
            net.B.ReliableReceived += p => atB.Add(Encoding.UTF8.GetString(p));

            for (int i = 0; i < count; i++)
            {
                net.A.SendReliable(Message(i));
                net.B.SendReliable(Message(i));
            }
            for (int step = 0; step < 3000 && (atA.Count < count || atB.Count < count); step++) net.Step(0.05);

            Assert.AreEqual(count, atA.Count);
            Assert.AreEqual(count, atB.Count);
        }

        [Test]
        public void SequenceWrapsAround()
        {
            // 순번이 65535를 넘어 0으로 돌아가도 끊기지 않아야 한다.
            // 왕복에 2스텝이 걸려 처리량이 스텝당 16개이므로 그보다 적게 넣는다.
            const int count = 66000;
            var net = new FakeNetwork(6, 0.0, 0.0);
            int received = 0;
            net.B.ReliableReceived += _ => received++;

            for (int i = 0; i < count; i++)
            {
                net.A.SendReliable(Message(i));
                if (i % 10 == 0) net.Step(0.25);
            }
            for (int step = 0; step < 100 && received < count; step++) net.Step(0.25);

            Assert.AreEqual(count, received);
        }

        // 채널 하나를 직접 돌려 재전송 시각을 관찰한다.
        private static int CountSends(ReliableChannel channel, double from, double to, double step = 0.01)
        {
            int sends = 0;
            for (double now = from; now < to; now += step) channel.Flush(now, (_, __) => sends++);
            return sends;
        }

        [Test]
        public void ResendTimeoutFollowsRoundTripTime()
        {
            const double rtt = 0.5;
            var channel = new ReliableChannel();
            double now = 0;

            // 왕복 0.5초인 회선에서 메시지를 여러 번 주고받는다.
            for (ushort seq = 1; seq <= 20; seq++)
            {
                channel.Send(new byte[1]);
                channel.Flush(now, (_, __) => { });
                now += rtt;
                channel.OnAck(seq, 0, now);
            }

            Assert.AreEqual(rtt, channel.SmoothedRtt, 0.01);
            Assert.Greater(channel.ResendTimeout, rtt);

            // 이제 확인이 오기 전에는 다시 보내지 않아야 한다 (초깃값 0.2초였다면 2번 보냈을 시간).
            channel.Send(new byte[1]);
            Assert.AreEqual(1, CountSends(channel, now, now + rtt));
        }

        [Test]
        public void RepeatedLossBacksOff()
        {
            var channel = new ReliableChannel();
            channel.Send(new byte[1]);

            // 간격이 0.2, 0.4, 0.8, 1.0, 1.0...으로 늘어나므로 3초 동안 0, 0.2, 0.6, 1.4, 2.4초에 보낸다.
            Assert.AreEqual(5, CountSends(channel, 0, 3));
        }

        [Test]
        public void RetransmittedMessageIsNotUsedForRoundTripTime()
        {
            var channel = new ReliableChannel();
            channel.Send(new byte[1]);
            CountSends(channel, 0, 0.3);   // 두 번 보냈다

            channel.OnAck(1, 0, 0.3);

            Assert.Less(channel.SmoothedRtt, 0.0);
        }

        [Test]
        public void StaleOrUnknownAcksAreIgnored()
        {
            var channel = new ReliableChannel();
            for (int i = 0; i < 3; i++) channel.Send(new byte[1]);
            channel.Flush(0, (_, __) => { });

            channel.OnAck(100, 0, 0.1);   // 보낸 적 없는 번호
            Assert.AreEqual(3, channel.PendingCount);

            channel.OnAck(2, 0, 0.1);
            Assert.AreEqual(1, channel.PendingCount);

            // 늦게 도착한 옛 확인이 새 번호를 확인한 것으로 처리되면 안 된다.
            channel.OnAck(1, 0, 0.1);
            channel.OnAck(ushort.MaxValue, 0, 0.1);
            Assert.AreEqual(1, channel.PendingCount);
        }

        [Test]
        public void IsNewerHandlesWraparound()
        {
            Assert.IsTrue(SeqMath.IsNewer(1, 0));
            Assert.IsFalse(SeqMath.IsNewer(0, 1));
            Assert.IsFalse(SeqMath.IsNewer(5, 5));
            Assert.IsTrue(SeqMath.IsNewer(0, 65535));
            Assert.IsFalse(SeqMath.IsNewer(65535, 0));
        }

        [Test]
        public void OlderUnreliablePacketsAreDropped()
        {
            var sender = new List<byte[]>();
            var a = new NetConnection(sender.Add, 0);
            var b = new NetConnection(_ => { }, 0);
            var received = new List<string>();
            b.UnreliableReceived += p => received.Add(Encoding.UTF8.GetString(p));

            a.SendUnreliable(Encoding.UTF8.GetBytes("first"), 0);
            a.SendUnreliable(Encoding.UTF8.GetBytes("second"), 0);

            // 두 번째가 먼저 도착하면 첫 번째는 버려져야 한다.
            foreach (int i in new[] { 1, 0 })
            {
                PacketHeader.TryRead(sender[i], sender[i].Length, out var header);
                b.Receive(header, sender[i], sender[i].Length, 0);
            }

            CollectionAssert.AreEqual(new[] { "second" }, received);
        }

        [Test]
        public void OversizedMessageIsRefused()
        {
            var a = new NetConnection(_ => { }, 0);
            Assert.IsFalse(a.SendReliable(new byte[ReliableChannel.MaxPayload + 1]));
        }

        [Test]
        public void ForeignPacketIsRefused()
        {
            var data = new byte[PacketHeader.Size];
            Assert.IsFalse(PacketHeader.TryRead(data, data.Length, out _));
            Assert.IsFalse(PacketHeader.TryRead(new byte[3], 3, out _));
        }

        [Test]
        public void SilenceCausesTimeout()
        {
            var a = new NetConnection(_ => { }, 0);
            Assert.IsFalse(a.IsTimedOut(NetConnection.TimeoutSeconds - 0.1));
            Assert.IsTrue(a.IsTimedOut(NetConnection.TimeoutSeconds + 0.1));
        }
    }
}
