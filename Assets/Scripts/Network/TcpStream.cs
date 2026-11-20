using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace BurgerCoop.Network
{
    public enum TcpFrameKind : byte
    {
        Hello = 0,      // 클라이언트 -> 호스트: 접속 요청 (프로토콜 버전, 데이터 해시)
        Welcome = 1,    // 호스트 -> 클라이언트: 접속 허가 (UDP 세션 토큰)
        Reject = 2,     // 호스트 -> 클라이언트: 접속 거절 (이유)
        Bye = 3,        // 나간다고 알림
        Ping = 4,       // 하트비트 겸 왕복 시간 측정 (보낸 시각)
        Pong = 5,       // Ping에 받은 내용을 그대로 돌려준다
        Message = 6,    // 게임 메시지 (신뢰성)
    }

    // TCP 연결 하나. TCP는 바이트 흐름이라 메시지 경계가 없으므로 [길이 4][종류 1][내용]으로 프레임을 나눈다.
    // 수신은 스레드에서 기다렸다가 큐에 넣고, 게임 로직은 메인 스레드에서 TryReceive로 꺼내 쓴다 (UdpTransport와 같은 방식).
    public class TcpStream : IDisposable
    {
        public readonly struct Frame
        {
            public readonly TcpFrameKind Kind;
            public readonly byte[] Payload;

            public Frame(TcpFrameKind kind, byte[] payload)
            {
                Kind = kind;
                Payload = payload;
            }
        }

        // 메시지 하나의 최대 크기. 이보다 큰 길이를 받으면 잘못된 상대로 보고 연결을 끊는다.
        public const int MaxPayload = 64 * 1024;

        private const int LengthSize = 4;
        private const int KindSize = 1;
        // 메인 스레드가 멈춘 동안 프레임이 쌓여도 메모리가 계속 늘지 않게 한다. 넘치면 비정상 상대로 보고 끊는다.
        private const int MaxQueuedFrames = 4096;
        // 상대가 읽지 않아 보내기 버퍼가 찼을 때 메인 스레드가 오래 멈추지 않게 한다. 넘기면 끊긴 것으로 본다.
        private const int SendTimeoutMs = 1000;
        private const int DisposeJoinMs = 500;

        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly Thread receiveThread;
        private readonly ConcurrentQueue<Frame> received = new ConcurrentQueue<Frame>();
        private readonly Queue<(long dueMs, byte[] data)> delayed = new Queue<(long, byte[])>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private volatile bool closed;

        // 네트워크 지연 테스트용. 보내는 프레임에만 적용한다. TCP는 유실이 없으므로 유실 시뮬레이션은 없다.
        public int SimulatedDelayMs { get; set; }

        // 상대가 연결을 닫았거나 오류가 났다. 닫히기 전에 받은 프레임은 큐에 남아 있다.
        public bool IsClosed => closed;

        public TcpStream(TcpClient client)
        {
            this.client = client;
            client.NoDelay = true;   // 작은 메시지를 모아 보내느라 늦어지지 않게 Nagle을 끈다
            client.SendTimeout = SendTimeoutMs;
            stream = client.GetStream();

            receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "TcpStream" };
            receiveThread.Start();
        }

        // 연결이 닫혔거나 내용이 너무 크면 false.
        public bool Send(TcpFrameKind kind, byte[] payload)
        {
            int payloadLength = payload?.Length ?? 0;
            if (closed || payloadLength > MaxPayload) return false;

            var buffer = new byte[LengthSize + KindSize + payloadLength];
            WriteInt(buffer, 0, KindSize + payloadLength);
            buffer[LengthSize] = (byte)kind;
            if (payloadLength > 0) Buffer.BlockCopy(payload, 0, buffer, LengthSize + KindSize, payloadLength);

            if (SimulatedDelayMs > 0)
            {
                delayed.Enqueue((clock.ElapsedMilliseconds + SimulatedDelayMs, buffer));
                return true;
            }
            WriteNow(buffer);
            return !closed;
        }

        public bool TryReceive(out Frame frame)
        {
            FlushDelayed();
            return received.TryDequeue(out frame);
        }

        private void FlushDelayed()
        {
            while (delayed.Count > 0 && delayed.Peek().dueMs <= clock.ElapsedMilliseconds)
                WriteNow(delayed.Dequeue().data);
        }

        private void WriteNow(byte[] buffer)
        {
            if (closed) return;
            try { stream.Write(buffer, 0, buffer.Length); }
            catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
            {
                closed = true;   // 상대가 사라졌다. NetPeer가 IsClosed를 보고 끊김으로 처리한다
            }
        }

        private void ReceiveLoop()
        {
            var lengthBuffer = new byte[LengthSize];
            try
            {
                while (!closed)
                {
                    if (!ReadExactly(lengthBuffer, LengthSize)) break;
                    int length = ReadInt(lengthBuffer, 0);
                    if (length < KindSize || length > KindSize + MaxPayload) break;   // 다른 프로그램이거나 깨진 흐름

                    var body = new byte[length];
                    if (!ReadExactly(body, length)) break;
                    if (received.Count >= MaxQueuedFrames) break;

                    var payload = new byte[length - KindSize];
                    Buffer.BlockCopy(body, KindSize, payload, 0, payload.Length);
                    received.Enqueue(new Frame((TcpFrameKind)body[0], payload));
                }
            }
            catch (Exception)
            {
                // 이 스레드에서 예외가 빠져나가면 프로그램 전체가 종료될 수 있으므로 모두 여기서 막는다.
            }
            // 큐에 넣은 뒤에 닫힘을 알린다. NetPeer는 닫힘을 먼저 읽고 큐를 비우므로 마지막 프레임(Bye 등)을 놓치지 않는다.
            closed = true;
        }

        // 상대가 연결을 닫으면 false.
        private bool ReadExactly(byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0) return false;
                offset += read;
            }
            return true;
        }

        private static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        private static int ReadInt(byte[] buffer, int offset) =>
            buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);

        public void Dispose()
        {
            // 지연 시뮬레이션에 걸려 있는 프레임(나간다는 알림 등)이 연결과 함께 사라지지 않게 먼저 보낸다.
            while (delayed.Count > 0) WriteNow(delayed.Dequeue().data);

            closed = true;
            try { client.Client.Shutdown(SocketShutdown.Send); }   // 보낸 내용을 다 전한 뒤 끝을 알린다
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { }
            client.Close();
            receiveThread.Join(DisposeJoinMs);
        }
    }
}
