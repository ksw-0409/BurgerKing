using System;

namespace BurgerCoop.Network
{
    public enum PacketKind : byte
    {
        Hello = 0,      // 클라이언트 -> 호스트: 접속 요청
        Welcome = 1,    // 호스트 -> 클라이언트: 접속 허가
        Reject = 2,     // 호스트 -> 클라이언트: 접속 거절
        Bye = 3,        // 나간다고 알림
        Ack = 4,        // 보낼 내용이 없을 때의 수신 확인 겸 하트비트
        Reliable = 5,
        Unreliable = 6,
    }

    // UDP 데이터그램 하나의 헤더. 모든 패킷이 신뢰성 채널의 수신 확인을 함께 싣는다.
    public struct PacketHeader
    {
        public const ushort ProtocolId = 0xB06C;
        public const int Size = 11;

        public PacketKind Kind;
        public ushort Sequence;
        public ushort AckCumulative;   // 이 번호까지는 전부 받았다
        public uint AckBits;           // AckCumulative + 1 + i 번을 받았으면 i번째 비트가 1

        public void Write(byte[] buffer)
        {
            WriteUShort(buffer, 0, ProtocolId);
            buffer[2] = (byte)Kind;
            WriteUShort(buffer, 3, Sequence);
            WriteUShort(buffer, 5, AckCumulative);
            WriteUShort(buffer, 7, (ushort)(AckBits & 0xFFFF));
            WriteUShort(buffer, 9, (ushort)(AckBits >> 16));
        }

        // 다른 프로그램이 보낸 패킷이나 잘린 패킷은 false를 돌려주어 버리게 한다.
        public static bool TryRead(byte[] buffer, int length, out PacketHeader header)
        {
            header = default;
            if (length < Size || ReadUShort(buffer, 0) != ProtocolId) return false;
            if (buffer[2] > (byte)PacketKind.Unreliable) return false;

            header.Kind = (PacketKind)buffer[2];
            header.Sequence = ReadUShort(buffer, 3);
            header.AckCumulative = ReadUShort(buffer, 5);
            header.AckBits = (uint)ReadUShort(buffer, 7) | ((uint)ReadUShort(buffer, 9) << 16);
            return true;
        }

        public static byte[] Build(PacketHeader header, byte[] payload)
        {
            int payloadLength = payload?.Length ?? 0;
            var buffer = new byte[Size + payloadLength];
            header.Write(buffer);
            if (payloadLength > 0) Buffer.BlockCopy(payload, 0, buffer, Size, payloadLength);
            return buffer;
        }

        public static byte[] PayloadOf(byte[] datagram, int length)
        {
            var payload = new byte[length - Size];
            Buffer.BlockCopy(datagram, Size, payload, 0, payload.Length);
            return payload;
        }

        private static void WriteUShort(byte[] buffer, int offset, ushort value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
        }

        private static ushort ReadUShort(byte[] buffer, int offset) =>
            (ushort)(buffer[offset] | (buffer[offset + 1] << 8));
    }

    // 16비트 순번은 65535 다음에 0으로 돌아가므로 단순 크기 비교를 쓸 수 없다.
    public static class SeqMath
    {
        public static bool IsNewer(ushort value, ushort than) => (short)(value - than) > 0;
    }
}
