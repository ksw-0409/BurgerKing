using System;

namespace BurgerCoop.Network
{
    // 위치 동기화용 UDP 데이터그램의 헤더. 신뢰성 메시지와 접속 절차는 TCP(TcpStream)로 보낸다.
    public struct UdpHeader
    {
        public const ushort ProtocolId = 0xB06C;
        public const int Size = 8;

        // 호스트가 Welcome으로 정해 준 값. 호스트는 이 값으로 상대의 UDP 주소를 알아낸다.
        public uint Token;
        // 늦게 도착한 옛 위치가 최신 위치를 덮지 않게 비교하는 순번
        public ushort Sequence;

        public static byte[] Build(UdpHeader header, byte[] payload)
        {
            int payloadLength = payload?.Length ?? 0;
            var buffer = new byte[Size + payloadLength];
            WriteUShort(buffer, 0, ProtocolId);
            WriteUShort(buffer, 2, (ushort)(header.Token & 0xFFFF));
            WriteUShort(buffer, 4, (ushort)(header.Token >> 16));
            WriteUShort(buffer, 6, header.Sequence);
            if (payloadLength > 0) Buffer.BlockCopy(payload, 0, buffer, Size, payloadLength);
            return buffer;
        }

        // 다른 프로그램이 보낸 패킷이나 잘린 패킷은 false를 돌려주어 버리게 한다.
        public static bool TryRead(byte[] buffer, out UdpHeader header)
        {
            header = default;
            if (buffer.Length < Size || ReadUShort(buffer, 0) != ProtocolId) return false;

            header.Token = (uint)ReadUShort(buffer, 2) | ((uint)ReadUShort(buffer, 4) << 16);
            header.Sequence = ReadUShort(buffer, 6);
            return true;
        }

        public static byte[] PayloadOf(byte[] datagram)
        {
            var payload = new byte[datagram.Length - Size];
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
