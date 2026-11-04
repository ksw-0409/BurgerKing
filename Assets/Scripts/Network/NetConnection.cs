using System;

namespace BurgerCoop.Network
{
    // 상대 한 명과의 연결. 소켓을 모르고 바이트만 주고받으므로 가짜 전송으로 유실 테스트를 할 수 있다.
    public class NetConnection
    {
        public const double TimeoutSeconds = 5.0;
        private const double HeartbeatInterval = 1.0;

        private readonly ReliableChannel reliable = new ReliableChannel();
        private readonly Action<byte[]> sendDatagram;
        private ushort unreliableSend;
        private ushort unreliableReceived;
        private bool hasUnreliable;
        private double lastSendTime;
        private double lastReceiveTime;

        public event Action<byte[]> ReliableReceived;
        public event Action<byte[]> UnreliableReceived;

        public int PendingReliable => reliable.PendingCount;

        public NetConnection(Action<byte[]> sendDatagram, double now)
        {
            this.sendDatagram = sendDatagram;
            lastSendTime = now;
            lastReceiveTime = now;
        }

        public double SmoothedRtt => reliable.SmoothedRtt;

        public double SecondsSinceReceive(double now) => now - lastReceiveTime;

        public bool IsTimedOut(double now) => SecondsSinceReceive(now) > TimeoutSeconds;

        public bool SendReliable(byte[] payload) => reliable.Send(payload);

        // 최신 상태 전송용. 유실되어도 다음 패킷이 덮어쓰므로 다시 보내지 않는다.
        public void SendUnreliable(byte[] payload, double now)
        {
            unreliableSend++;
            Transmit(PacketKind.Unreliable, unreliableSend, payload, now);
        }

        public void Update(double now)
        {
            reliable.Flush(now, (seq, payload) => Transmit(PacketKind.Reliable, seq, payload, now));

            // 일반 패킷에 확인이 함께 실려 나갔으면 ClearAckDirty가 불렸으므로 여기서 보내지 않는다.
            if (reliable.AckDirty || now - lastSendTime >= HeartbeatInterval)
                Transmit(PacketKind.Ack, 0, null, now);
        }

        public void Receive(PacketHeader header, byte[] datagram, int length, double now)
        {
            lastReceiveTime = now;
            reliable.OnAck(header.AckCumulative, header.AckBits, now);

            switch (header.Kind)
            {
                case PacketKind.Reliable:
                    reliable.OnReceive(header.Sequence, PacketHeader.PayloadOf(datagram, length),
                        payload => ReliableReceived?.Invoke(payload));
                    break;
                case PacketKind.Unreliable:
                    // 늦게 도착한 옛 상태가 최신 상태를 덮지 않게 버린다.
                    if (hasUnreliable && !SeqMath.IsNewer(header.Sequence, unreliableReceived)) break;
                    hasUnreliable = true;
                    unreliableReceived = header.Sequence;
                    UnreliableReceived?.Invoke(PacketHeader.PayloadOf(datagram, length));
                    break;
            }
        }

        private void Transmit(PacketKind kind, ushort sequence, byte[] payload, double now)
        {
            var header = new PacketHeader
            {
                Kind = kind,
                Sequence = sequence,
                AckCumulative = reliable.AckCumulative,
                AckBits = reliable.AckBits,
            };
            sendDatagram(PacketHeader.Build(header, payload));
            reliable.ClearAckDirty();
            lastSendTime = now;
        }
    }
}
