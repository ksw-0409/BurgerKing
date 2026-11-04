using System;
using System.Collections.Generic;

namespace BurgerCoop.Network
{
    // 순서를 보장하는 신뢰성 전송. 메시지마다 순번을 붙이고, 확인받을 때까지 다시 보낸다.
    // 받는 쪽은 비어 있는 번호가 채워질 때까지 뒤 번호를 들고 기다린다.
    public class ReliableChannel
    {
        public const int MaxPayload = 1200;

        // 확인 비트필드가 32개이므로 그 범위 안의 메시지만 동시에 보낸다.
        private const int WindowSize = 32;

        // 재전송 대기 시간. 왕복 시간을 재기 전에는 초깃값을 쓰고, 재고 나면 회선에 맞춘다.
        private const double InitialResendTimeout = 0.2;
        private const double MinResendTimeout = 0.1;
        private const double MaxResendTimeout = 1.0;
        private const int MaxBackoffShift = 4;

        // 왕복 시간 추정 계수 (TCP 표준 RFC 6298의 값)
        private const double RttGain = 0.125;
        private const double RttVarianceGain = 0.25;
        private const double RttVarianceWeight = 4.0;

        private class Pending
        {
            public byte[] Payload;
            public double LastSent;
            public double NextResend = double.NegativeInfinity;
            public int SendCount;
        }

        private readonly Dictionary<ushort, Pending> pending = new Dictionary<ushort, Pending>();
        private readonly Dictionary<ushort, byte[]> outOfOrder = new Dictionary<ushort, byte[]>();
        private ushort nextSend = 1;
        private ushort oldestUnacked = 1;
        private ushort nextExpected = 1;
        private double smoothedRtt = -1.0;   // 음수면 아직 재지 못했다
        private double rttVariance;
        private double resendTimeout = InitialResendTimeout;

        // 수신 확인을 보내야 하는 상태 (받은 게 있는데 아직 답하지 않음)
        public bool AckDirty { get; private set; }
        public int PendingCount => pending.Count;
        public double ResendTimeout => resendTimeout;

        // 왕복 시간 추정값(초). 아직 재지 못했으면 음수.
        public double SmoothedRtt => smoothedRtt;
        public ushort AckCumulative => (ushort)(nextExpected - 1);

        public uint AckBits
        {
            get
            {
                uint bits = 0;
                for (int i = 0; i < WindowSize; i++)
                    if (outOfOrder.ContainsKey((ushort)(nextExpected + i))) bits |= 1u << i;
                return bits;
            }
        }

        public void ClearAckDirty() => AckDirty = false;

        // 너무 큰 메시지는 조각내지 않고 거절한다. 현재 메시지는 모두 이 크기 안에 들어간다.
        public bool Send(byte[] payload)
        {
            if (payload == null || payload.Length > MaxPayload) return false;

            pending[nextSend] = new Pending { Payload = payload };
            nextSend++;
            return true;
        }

        // 지금 보내야 할 패킷을 모두 내보낸다 (처음 전송과 재전송).
        public void Flush(double now, Action<ushort, byte[]> transmit)
        {
            for (int i = 0; i < WindowSize; i++)
            {
                var seq = (ushort)(oldestUnacked + i);
                if (!pending.TryGetValue(seq, out var message)) continue;
                if (now < message.NextResend) continue;

                // 연달아 유실되면 혼잡일 수 있으므로 간격을 두 배씩 늘린다.
                int shift = Math.Min(message.SendCount, MaxBackoffShift);
                message.SendCount++;
                message.LastSent = now;
                message.NextResend = now + Math.Min(resendTimeout * (1 << shift), MaxResendTimeout);
                transmit(seq, message.Payload);
            }
        }

        // 상대가 보낸 확인을 반영한다.
        public void OnAck(ushort cumulative, uint bits, double now)
        {
            // 아직 확인받지 않은 범위(oldestUnacked - 1 ~ 보낸 마지막 번호) 밖이면 늦게 온 옛 확인이거나 잘못된 패킷이다.
            // 옛 확인을 그대로 쓰면 순번이 절반 넘게 벌어졌을 때 미래 번호로 오해할 수 있어 버린다.
            var floor = (ushort)(oldestUnacked - 1);
            if ((ushort)(cumulative - floor) > (ushort)(nextSend - oldestUnacked)) return;

            while (oldestUnacked != (ushort)(cumulative + 1))
            {
                Acknowledge(oldestUnacked, now);
                oldestUnacked++;
            }

            for (int i = 0; i < WindowSize; i++)
                if ((bits & (1u << i)) != 0)
                    Acknowledge((ushort)(cumulative + 1 + i), now);

            // 선택 확인으로 앞쪽이 비었으면 창을 앞으로 민다
            while (oldestUnacked != nextSend && !pending.ContainsKey(oldestUnacked)) oldestUnacked++;
        }

        private void Acknowledge(ushort seq, double now)
        {
            if (!pending.TryGetValue(seq, out var message)) return;

            pending.Remove(seq);

            // 재전송한 메시지는 어느 전송에 대한 확인인지 알 수 없어 측정에 쓰지 않는다 (Karn 알고리즘).
            if (message.SendCount == 1) UpdateRtt(now - message.LastSent);
        }

        private void UpdateRtt(double sample)
        {
            if (smoothedRtt < 0.0)
            {
                smoothedRtt = sample;
                rttVariance = sample / 2.0;
            }
            else
            {
                rttVariance += RttVarianceGain * (Math.Abs(smoothedRtt - sample) - rttVariance);
                smoothedRtt += RttGain * (sample - smoothedRtt);
            }

            double timeout = smoothedRtt + RttVarianceWeight * rttVariance;
            resendTimeout = Math.Max(MinResendTimeout, Math.Min(timeout, MaxResendTimeout));
        }

        // 받은 메시지를 처리하고, 순서가 맞아 전달 가능한 것을 차례로 deliver에 넘긴다.
        public void OnReceive(ushort seq, byte[] payload, Action<byte[]> deliver)
        {
            AckDirty = true;   // 중복이어도 답한다. 앞선 확인이 유실되어 상대가 다시 보낸 것일 수 있다

            if (SeqMath.IsNewer(nextExpected, seq)) return;                   // 이미 전달함
            if ((ushort)(seq - nextExpected) >= WindowSize) return;           // 창 밖

            outOfOrder[seq] = payload;
            while (outOfOrder.TryGetValue(nextExpected, out var ready))
            {
                outOfOrder.Remove(nextExpected);
                nextExpected++;
                deliver(ready);
            }
        }
    }
}
