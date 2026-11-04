using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace BurgerCoop.Network
{
    // UDP 소켓. 수신은 스레드에서 기다렸다가 큐에 넣고, 게임 로직은 메인 스레드에서 Poll로 꺼내 쓴다.
    public class UdpTransport : IDisposable
    {
        public readonly struct Datagram
        {
            public readonly IPEndPoint From;
            public readonly byte[] Data;

            public Datagram(IPEndPoint from, byte[] data)
            {
                From = from;
                Data = data;
            }
        }

        private readonly struct DelayedSend
        {
            public readonly long DueMs;
            public readonly byte[] Data;
            public readonly IPEndPoint To;

            public DelayedSend(long dueMs, byte[] data, IPEndPoint to)
            {
                DueMs = dueMs;
                Data = data;
                To = to;
            }
        }

        // 메인 스레드가 멈춘 동안 패킷이 쏟아져도 메모리가 계속 늘지 않게 한다. 넘치면 유실로 처리된다.
        private const int MaxQueuedDatagrams = 1024;
        private const int SocketErrorRetryMs = 50;

        // Windows 전용 소켓 옵션. 끄면 상대 포트가 닫혀 있어도 Receive가 예외를 던지지 않는다.
        private const int SioUdpConnectionReset = unchecked((int)0x9800000C);

        private readonly UdpClient socket;
        private readonly Thread receiveThread;
        private readonly ConcurrentQueue<Datagram> received = new ConcurrentQueue<Datagram>();
        private readonly Queue<DelayedSend> delayed = new Queue<DelayedSend>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Random random = new Random();
        private volatile bool disposed;

        // 네트워크 불량 테스트용. 보내는 패킷에만 적용한다.
        public float SimulatedLoss { get; set; }
        public int SimulatedDelayMs { get; set; }

        public int LocalPort => ((IPEndPoint)socket.Client.LocalEndPoint).Port;

        // port가 0이면 운영체제가 빈 포트를 고른다 (클라이언트). 포트가 사용 중이면 SocketException을 던진다.
        public UdpTransport(int port)
        {
            socket = new UdpClient(AddressFamily.InterNetwork);
            socket.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            DisableConnectionResetErrors();

            receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "UdpTransport" };
            receiveThread.Start();
        }

        private void DisableConnectionResetErrors()
        {
            try
            {
                socket.Client.IOControl(SioUdpConnectionReset, new byte[] { 0 }, null);
            }
            catch (Exception e) when (e is SocketException || e is NotSupportedException || e is PlatformNotSupportedException)
            {
                // 지원하지 않는 환경이면 ReceiveLoop의 예외 처리로 충분하다.
            }
        }

        public void Send(byte[] data, IPEndPoint to)
        {
            if (disposed) return;
            if (SimulatedLoss > 0f && random.NextDouble() < SimulatedLoss) return;

            if (SimulatedDelayMs > 0)
            {
                delayed.Enqueue(new DelayedSend(clock.ElapsedMilliseconds + SimulatedDelayMs, data, to));
                return;
            }
            SendNow(data, to);
        }

        public bool TryReceive(out Datagram datagram)
        {
            FlushDelayed();
            return received.TryDequeue(out datagram);
        }

        private void FlushDelayed()
        {
            while (delayed.Count > 0 && delayed.Peek().DueMs <= clock.ElapsedMilliseconds)
            {
                var item = delayed.Dequeue();
                SendNow(item.Data, item.To);
            }
        }

        private void SendNow(byte[] data, IPEndPoint to)
        {
            try { socket.Send(data, data.Length, to); }
            catch (SocketException) { }           // 상대가 사라졌으면 하트비트 시간 초과로 처리된다
            catch (ObjectDisposedException) { }
        }

        private void ReceiveLoop()
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (!disposed)
            {
                try
                {
                    byte[] data = socket.Receive(ref from);
                    if (received.Count < MaxQueuedDatagrams)
                        received.Enqueue(new Datagram(new IPEndPoint(from.Address, from.Port), data));
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (Exception)
                {
                    // 이 스레드에서 예외가 빠져나가면 프로그램 전체가 종료될 수 있으므로 모두 여기서 막는다.
                    // 네트워크 어댑터가 꺼지는 등 오류가 계속되면 CPU를 태우지 않게 쉬고,
                    // 소켓이 정말 못 쓰게 되었다면 패킷이 끊기므로 시간 초과로 처리된다.
                    if (disposed) return;
                    Thread.Sleep(SocketErrorRetryMs);
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;

            // 지연 시뮬레이션에 걸려 있는 패킷(나간다는 알림 등)이 소켓과 함께 사라지지 않게 먼저 보낸다.
            while (delayed.Count > 0)
            {
                var item = delayed.Dequeue();
                SendNow(item.Data, item.To);
            }

            disposed = true;
            socket.Close();
            receiveThread.Join(500);
        }
    }
}
