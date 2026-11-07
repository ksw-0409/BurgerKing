using System;
using System.Net;

namespace BurgerCoop.Network
{
    public enum RejectReason : byte
    {
        Full = 0,
        VersionMismatch = 1,
    }

    // 접속 절차와 끊김 감지를 맡는다. 호스트는 한 명만 받고, 클라이언트는 응답이 올 때까지 접속 요청을 반복한다.
    public class NetPeer : IDisposable
    {
        public const byte ProtocolVersion = 10;   // 메시지 형식이 바뀌면 올린다
        public const int DefaultPort = 7777;

        private const double HelloInterval = 0.5;
        private const double ConnectTimeout = 5.0;
        private const int ByeRepeat = 3;   // 비신뢰성이라 유실 대비. 다 유실되면 상대는 시간 초과로 알게 된다

        private readonly UdpTransport transport;
        private readonly uint contentHash;
        private readonly bool isHost;
        private IPEndPoint remote;
        private NetConnection connection;
        private double startTime = double.NaN;
        private double lastHello = double.NegativeInfinity;
        private bool closed;

        public event Action Connected;
        public event Action<string> Disconnected;
        public event Action<byte[]> ReliableReceived;
        public event Action<byte[]> UnreliableReceived;

        public bool IsHost => isHost;
        public bool IsConnected => connection != null && !closed;
        public UdpTransport Transport => transport;

        // 왕복 시간 추정값(초). 아직 재지 못했으면 음수.
        public double SmoothedRtt => connection != null ? connection.SmoothedRtt : -1.0;

        public double SecondsSinceReceive(double now) => connection != null ? connection.SecondsSinceReceive(now) : 0.0;

        private NetPeer(UdpTransport transport, uint contentHash, bool isHost, IPEndPoint remote)
        {
            this.transport = transport;
            this.contentHash = contentHash;
            this.isHost = isHost;
            this.remote = remote;
        }

        public static NetPeer Host(UdpTransport transport, uint contentHash) =>
            new NetPeer(transport, contentHash, true, null);

        public static NetPeer Client(UdpTransport transport, uint contentHash, IPEndPoint host) =>
            new NetPeer(transport, contentHash, false, host);

        public bool SendReliable(byte[] payload) => connection != null && connection.SendReliable(payload);

        public void SendUnreliable(byte[] payload, double now)
        {
            if (connection != null) connection.SendUnreliable(payload, now);
        }

        public void Update(double now)
        {
            if (closed) return;
            if (double.IsNaN(startTime)) startTime = now;

            while (!closed && transport.TryReceive(out var datagram)) Handle(datagram, now);
            if (closed) return;

            if (connection != null)
            {
                connection.Update(now);
                if (connection.IsTimedOut(now)) Close("CONNECTION LOST");
                return;
            }

            if (isHost) return;

            if (now - startTime > ConnectTimeout)
            {
                Close("NO RESPONSE FROM HOST");
                return;
            }
            if (now - lastHello >= HelloInterval)
            {
                lastHello = now;
                SendControl(PacketKind.Hello, new[]
                {
                    ProtocolVersion, (byte)contentHash, (byte)(contentHash >> 8),
                    (byte)(contentHash >> 16), (byte)(contentHash >> 24),
                }, remote);
            }
        }

        private void Handle(UdpTransport.Datagram datagram, double now)
        {
            if (!PacketHeader.TryRead(datagram.Data, datagram.Data.Length, out var header)) return;

            if (isHost && header.Kind == PacketKind.Hello)
            {
                HandleHello(datagram, now);
                return;
            }

            // 연결된 상대가 아닌 곳에서 온 패킷은 무시한다.
            if (remote == null || !remote.Equals(datagram.From)) return;

            switch (header.Kind)
            {
                case PacketKind.Welcome:
                    if (!isHost && connection == null) Accept(now);
                    break;
                case PacketKind.Reject:
                    if (connection == null) Close(RejectText(datagram.Data));
                    break;
                case PacketKind.Bye:
                    Close("OTHER PLAYER LEFT");
                    break;
                case PacketKind.Ack:
                case PacketKind.Reliable:
                case PacketKind.Unreliable:
                    connection?.Receive(header, datagram.Data, datagram.Data.Length, now);
                    break;
            }
        }

        private void HandleHello(UdpTransport.Datagram datagram, double now)
        {
            // 버전을 먼저 본다. 방이 비기를 기다려도 소용없는 상대에게 "방이 찼다"고 답하지 않게 한다.
            if (!IsCompatible(datagram.Data))
            {
                SendControl(PacketKind.Reject, new[] { (byte)RejectReason.VersionMismatch }, datagram.From);
                return;
            }
            if (remote != null && !remote.Equals(datagram.From))
            {
                SendControl(PacketKind.Reject, new[] { (byte)RejectReason.Full }, datagram.From);
                return;
            }

            // 환영 패킷이 유실되면 클라이언트가 다시 요청하므로, 이미 받은 상대여도 다시 답한다.
            SendControl(PacketKind.Welcome, null, datagram.From);
            if (connection != null) return;

            remote = datagram.From;
            Accept(now);
        }

        private bool IsCompatible(byte[] data)
        {
            const int length = PacketHeader.Size + 5;
            if (data.Length < length) return false;

            int offset = PacketHeader.Size;
            uint hash = (uint)(data[offset + 1] | (data[offset + 2] << 8) | (data[offset + 3] << 16) | (data[offset + 4] << 24));
            return data[offset] == ProtocolVersion && hash == contentHash;
        }

        private void Accept(double now)
        {
            connection = new NetConnection(data => transport.Send(data, remote), now);
            connection.ReliableReceived += payload => ReliableReceived?.Invoke(payload);
            connection.UnreliableReceived += payload => UnreliableReceived?.Invoke(payload);
            Connected?.Invoke();
        }

        private static string RejectText(byte[] data)
        {
            bool full = data.Length > PacketHeader.Size && data[PacketHeader.Size] == (byte)RejectReason.Full;
            return full ? "ROOM IS FULL" : "GAME VERSION DOES NOT MATCH";
        }

        private void SendControl(PacketKind kind, byte[] payload, IPEndPoint to)
        {
            transport.Send(PacketHeader.Build(new PacketHeader { Kind = kind }, payload), to);
        }

        private void Close(string reason)
        {
            if (closed) return;
            closed = true;
            Disconnected?.Invoke(reason);
        }

        // 일부러 나갈 때 상대가 시간 초과를 기다리지 않게 알린다.
        // 클라이언트는 접속 대기 중에 취소해도 알린다. 호스트가 이미 받아 주었다면 혼자 판이 시작된 채로 남기 때문이다.
        public void Dispose()
        {
            if (remote != null && !closed)
                for (int i = 0; i < ByeRepeat; i++) SendControl(PacketKind.Bye, null, remote);

            closed = true;
            transport.Dispose();
        }
    }
}
