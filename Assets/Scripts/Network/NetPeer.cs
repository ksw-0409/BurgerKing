using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace BurgerCoop.Network
{
    public enum RejectReason : byte
    {
        Full = 0,
        VersionMismatch = 1,
        MatchOver = 2,   // 판이 끝나 결과창을 보는 중이라 새로 들어올 수 없다
    }

    // 상대 한 명과의 연결. 접속 절차, 신뢰성 메시지, 하트비트는 TCP로, 위치 같은 최신 상태는 UDP로 보낸다.
    // 호스트는 TCP와 UDP를 같은 포트 번호로 열고 한 명만 받는다.
    // 호스트는 상대가 나가도 닫히지 않고 다음 접속을 기다린다(재접속). 클라이언트는 호스트와 끊기면 닫힌다.
    public class NetPeer : IDisposable
    {
        private struct PendingClient
        {
            public TcpStream Stream;
            public double Since;
        }

        public const byte ProtocolVersion = 15;   // 메시지 형식이 바뀌면 올린다
        public const int DefaultPort = 7777;
        public const int MaxReliablePayload = TcpStream.MaxPayload;
        public const double TimeoutSeconds = 5.0;

        private const double ConnectTimeout = 5.0;
        private const double HeartbeatInterval = 1.0;
        private const double RttGain = 0.125;   // 왕복 시간 지수 평균에서 새 측정값의 비중
        private const int HelloLength = 5;      // 버전 1 + 데이터 해시 4
        private const int TokenLength = 4;
        private const int PingLength = 8;       // 보낸 시각(double)

        private readonly UdpTransport transport;
        private readonly uint contentHash;
        private readonly bool isHost;
        private readonly IPEndPoint hostEndPoint;   // 클라이언트만: 호스트의 TCP, UDP 주소 (같은 포트)
        private readonly TcpListener listener;      // 호스트만
        private readonly List<PendingClient> pending = new List<PendingClient>();
        private readonly TcpClient connectingClient;   // 클라이언트만
        private readonly Task connectTask;

        private TcpStream tcp;
        private IPEndPoint udpRemote;
        private uint token;
        private ushort unreliableSend;
        private ushort unreliableReceived;
        private bool hasUnreliable;
        private double startTime = double.NaN;
        private double lastReceiveTime;
        private double lastPingTime;
        private double smoothedRtt = -1.0;
        private bool connected;
        private bool closed;

        public event Action Connected;
        // 이 연결이 완전히 닫혔다. 클라이언트에서만 접속 중 끊김에 쓰인다(호스트는 RemoteLeft).
        public event Action<string> Disconnected;
        // 호스트만: 상대가 나갔다. 연결은 닫히지 않고 다음 접속을 기다린다.
        public event Action<string> RemoteLeft;
        public event Action<byte[]> ReliableReceived;
        public event Action<byte[]> UnreliableReceived;

        public bool IsHost => isHost;
        public bool IsConnected => connected && !closed;
        public UdpTransport Transport => transport;
        // 호스트만: 새 상대를 받을지. 판이 끝난 뒤에는 거절한다.
        public bool AcceptingClients { get; set; } = true;

        // 왕복 시간 추정값(초). 아직 재지 못했으면 음수.
        public double SmoothedRtt => smoothedRtt;

        public double SecondsSinceReceive(double now) => connected ? now - lastReceiveTime : 0.0;

        // 포트가 사용 중이면 SocketException을 던진다.
        private NetPeer(UdpTransport transport, uint contentHash)
        {
            this.transport = transport;
            this.contentHash = contentHash;
            isHost = true;
            listener = new TcpListener(IPAddress.Any, transport.LocalPort);
            listener.Start();
        }

        private NetPeer(UdpTransport transport, uint contentHash, IPEndPoint host)
        {
            this.transport = transport;
            this.contentHash = contentHash;
            hostEndPoint = host;
            connectingClient = new TcpClient(AddressFamily.InterNetwork);
            // 접속을 기다리는 동안 메인 스레드가 멈추지 않게 비동기로 붙는다. 결과는 Update에서 확인한다.
            connectTask = connectingClient.ConnectAsync(host.Address, host.Port);
            // 실패한 작업의 예외를 아무도 읽지 않으면 나중에 GC 때 오류로 기록되므로 여기서 읽어 둔다.
            connectTask.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }

        public static NetPeer Host(UdpTransport transport, uint contentHash) =>
            new NetPeer(transport, contentHash);

        public static NetPeer Client(UdpTransport transport, uint contentHash, IPEndPoint host) =>
            new NetPeer(transport, contentHash, host);

        // 연결이 없거나 내용이 너무 크면 false.
        public bool SendReliable(byte[] payload) =>
            IsConnected && payload != null && tcp.Send(TcpFrameKind.Message, payload);

        // 최신 상태 전송용. 유실되어도 다음 패킷이 덮어쓰므로 다시 보내지 않는다.
        // 호스트는 상대의 첫 UDP 패킷을 받기 전까지 주소를 몰라 보내지 않는다.
        public void SendUnreliable(byte[] payload, double now)
        {
            IPEndPoint target = isHost ? udpRemote : hostEndPoint;
            if (!IsConnected || target == null) return;

            unreliableSend++;
            transport.Send(UdpHeader.Build(new UdpHeader { Token = token, Sequence = unreliableSend }, payload), target);
        }

        public void Update(double now)
        {
            if (closed) return;
            if (double.IsNaN(startTime)) startTime = now;

            if (isHost) AcceptPending(now);
            else if (tcp == null) UpdateConnect();

            if (!closed && tcp != null) ReceiveTcp(now);
            if (!closed) ReceiveUdp(now);
            if (closed) return;

            if (connected)
            {
                SendHeartbeat(now);
                if (now - lastReceiveTime > TimeoutSeconds) LoseRemote("CONNECTION LOST");
            }
            else if (!isHost && now - startTime > ConnectTimeout)
            {
                Close("NO RESPONSE FROM HOST");
            }
        }

        // --- 접속 ---

        private void UpdateConnect()
        {
            if (!connectTask.IsCompleted) return;
            if (connectTask.IsFaulted || connectTask.IsCanceled)
            {
                Close("NO RESPONSE FROM HOST");
                return;
            }

            tcp = new TcpStream(connectingClient) { SimulatedDelayMs = transport.SimulatedDelayMs };
            tcp.Send(TcpFrameKind.Hello, new[]
            {
                ProtocolVersion, (byte)contentHash, (byte)(contentHash >> 8),
                (byte)(contentHash >> 16), (byte)(contentHash >> 24),
            });
        }

        // 새 TCP 연결은 Hello를 받을 때까지 대기열에 둔다. 버전 확인 전에는 상대로 인정하지 않는다.
        private void AcceptPending(double now)
        {
            while (listener.Pending())
                pending.Add(new PendingClient { Stream = new TcpStream(listener.AcceptTcpClient()), Since = now });

            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var candidate = pending[i];
                if (candidate.Stream.TryReceive(out var frame))
                {
                    pending.RemoveAt(i);
                    HandleHello(candidate.Stream, frame, now);
                }
                else if (candidate.Stream.IsClosed || now - candidate.Since > ConnectTimeout)
                {
                    pending.RemoveAt(i);
                    candidate.Stream.Dispose();
                }
            }
        }

        private void HandleHello(TcpStream stream, TcpStream.Frame frame, double now)
        {
            // 버전을 먼저 본다. 방이 비기를 기다려도 소용없는 상대에게 "방이 찼다"고 답하지 않게 한다.
            if (frame.Kind != TcpFrameKind.Hello || !IsCompatible(frame.Payload))
            {
                Refuse(stream, RejectReason.VersionMismatch);
                return;
            }
            if (tcp != null)
            {
                Refuse(stream, RejectReason.Full);
                return;
            }
            if (!AcceptingClients)
            {
                Refuse(stream, RejectReason.MatchOver);
                return;
            }

            tcp = stream;
            tcp.SimulatedDelayMs = transport.SimulatedDelayMs;
            token = NewToken();
            tcp.Send(TcpFrameKind.Welcome, BitConverter.GetBytes(token));
            OnConnected(now);
        }

        private static void Refuse(TcpStream stream, RejectReason reason)
        {
            stream.Send(TcpFrameKind.Reject, new[] { (byte)reason });
            stream.Dispose();
        }

        private bool IsCompatible(byte[] hello)
        {
            if (hello.Length < HelloLength) return false;
            uint hash = (uint)(hello[1] | (hello[2] << 8) | (hello[3] << 16) | (hello[4] << 24));
            return hello[0] == ProtocolVersion && hash == contentHash;
        }

        // 0은 "아직 없음"과 헷갈리지 않게 피한다.
        private static uint NewToken()
        {
            var bytes = Guid.NewGuid().ToByteArray();
            uint value = BitConverter.ToUInt32(bytes, 0);
            return value == 0 ? 1u : value;
        }

        private void OnConnected(double now)
        {
            connected = true;
            lastReceiveTime = now;
            lastPingTime = now;
            Connected?.Invoke();
        }

        // --- 수신 ---

        private void ReceiveTcp(double now)
        {
            // 닫힘을 먼저 읽는다. 수신 스레드는 마지막 프레임을 큐에 넣은 뒤에 닫힘을 표시하므로 Bye를 놓치지 않는다.
            // 호스트는 Bye를 받으면 연결을 내려놓으므로(tcp == null) 매번 확인한다.
            bool wasClosed = tcp.IsClosed;
            while (!closed && tcp != null && tcp.TryReceive(out var frame)) HandleFrame(frame, now);
            if (!closed && tcp != null && wasClosed) LoseRemote(connected ? "CONNECTION LOST" : "NO RESPONSE FROM HOST");
        }

        private void HandleFrame(TcpStream.Frame frame, double now)
        {
            lastReceiveTime = now;
            switch (frame.Kind)
            {
                case TcpFrameKind.Welcome:
                    if (!isHost && !connected && frame.Payload.Length >= TokenLength)
                    {
                        token = BitConverter.ToUInt32(frame.Payload, 0);
                        OnConnected(now);
                    }
                    break;
                case TcpFrameKind.Reject:
                    if (!isHost && !connected) Close(RejectText(frame.Payload));
                    break;
                case TcpFrameKind.Bye:
                    LoseRemote("OTHER PLAYER LEFT");
                    break;
                case TcpFrameKind.Ping:
                    tcp.Send(TcpFrameKind.Pong, frame.Payload);
                    break;
                case TcpFrameKind.Pong:
                    if (frame.Payload.Length >= PingLength) MeasureRtt(now - BitConverter.ToDouble(frame.Payload, 0));
                    break;
                case TcpFrameKind.Message:
                    if (connected) ReliableReceived?.Invoke(frame.Payload);
                    break;
            }
        }

        private void ReceiveUdp(double now)
        {
            while (!closed && transport.TryReceive(out var datagram))
            {
                // 토큰이 맞지 않으면 다른 프로그램이거나 이전 판의 패킷이다.
                if (!connected || !UdpHeader.TryRead(datagram.Data, out var header) || header.Token != token) continue;

                // 공유기를 거치면 보낸 포트가 바뀔 수 있으므로 매번 최신 주소로 갱신한다.
                if (isHost) udpRemote = datagram.From;
                lastReceiveTime = now;

                // 늦게 도착한 옛 상태가 최신 상태를 덮지 않게 버린다.
                if (hasUnreliable && !SeqMath.IsNewer(header.Sequence, unreliableReceived)) continue;
                hasUnreliable = true;
                unreliableReceived = header.Sequence;
                UnreliableReceived?.Invoke(UdpHeader.PayloadOf(datagram.Data));
            }
        }

        // --- 하트비트 ---

        // TCP는 상대가 말없이 사라져도 바로 알려 주지 않으므로, 주기적으로 보내고 받아서 끊김을 감지한다.
        private void SendHeartbeat(double now)
        {
            tcp.SimulatedDelayMs = transport.SimulatedDelayMs;
            if (now - lastPingTime < HeartbeatInterval) return;

            lastPingTime = now;
            tcp.Send(TcpFrameKind.Ping, BitConverter.GetBytes(now));
        }

        private void MeasureRtt(double sample)
        {
            if (sample < 0) return;
            smoothedRtt = smoothedRtt < 0 ? sample : smoothedRtt + RttGain * (sample - smoothedRtt);
        }

        private static string RejectText(byte[] payload)
        {
            var reason = payload.Length > 0 ? (RejectReason)payload[0] : RejectReason.VersionMismatch;
            switch (reason)
            {
                case RejectReason.Full: return "ROOM IS FULL";
                case RejectReason.MatchOver: return "MATCH ALREADY ENDED";
                default: return "GAME VERSION DOES NOT MATCH";
            }
        }

        // 상대와의 연결이 끊겼다. 호스트는 그 연결만 내려놓고 다음 접속을 기다리며, 클라이언트는 닫힌다.
        private void LoseRemote(string reason)
        {
            if (isHost) DropRemote(reason);
            else Close(reason);
        }

        // 연결 하나에 딸린 값을 모두 처음으로 돌린다. 토큰을 지우므로 나간 상대가 늦게 보낸 UDP 패킷은 버려진다.
        private void DropRemote(string reason)
        {
            bool wasConnected = connected;
            tcp?.Dispose();
            tcp = null;
            udpRemote = null;
            token = 0;
            connected = false;
            hasUnreliable = false;
            unreliableSend = 0;
            unreliableReceived = 0;
            smoothedRtt = -1.0;
            if (wasConnected) RemoteLeft?.Invoke(reason);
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
            if (tcp != null && !closed) tcp.Send(TcpFrameKind.Bye, null);
            closed = true;

            tcp?.Dispose();
            foreach (var candidate in pending) candidate.Stream.Dispose();
            pending.Clear();
            listener?.Stop();
            if (tcp == null) connectingClient?.Close();
            transport.Dispose();
        }
    }
}
