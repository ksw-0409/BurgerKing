using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using BurgerCoop.Kitchen;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BurgerCoop.Network
{
    public enum SessionMode
    {
        None = 0,     // 시작 화면
        Solo = 1,
        Host = 2,
        Client = 3,
    }

    // 메뉴에서 만든 연결을 게임 씬까지 이어 주는 객체. 씬이 바뀌어도 남아서 연결을 유지하고 씬 전환을 맡는다.
    public class NetworkSession : MonoBehaviour
    {
        public const string MenuSceneName = "MainMenu";
        public const string GameSceneName = "Main";

        private const int Ipv4PartCount = 4;

        public static NetworkSession Instance { get; private set; }

        // 게임 중 끊겨 메뉴로 돌아온 뒤 보여줄 문구
        public static string PendingStatus;
        // 마지막으로 참가한 호스트 주소. 나갔다가 다시 들어올 때 연결 창에 미리 채운다.
        public static string LastHostAddress;

        private const string RejoinHint = "\nJOIN AGAIN TO REJOIN";

        private readonly Queue<byte[]> bufferedReliable = new Queue<byte[]>();
        private Action<byte[]> reliableHandler;
        private Action<byte[]> unreliableHandler;
        private bool loadingGame;

        public SessionMode Mode { get; private set; }
        public NetPeer Peer { get; private set; }
        public bool IsLoadingGame => loadingGame;
        // 혼자 하기에서 고른 캐릭터. 2인 협동은 시작 위치로 정해지므로 쓰지 않는다.
        public PlayerCharacter SoloCharacter { get; private set; }
        // 판이 끝나 결과창을 보는 중이다. 이때 상대가 나가도 메뉴로 끌려가지 않고 결과창에 남는다.
        // 호스트는 이때부터 새 접속을 받지 않는다.
        public bool MatchFinished
        {
            get => matchFinished;
            set
            {
                matchFinished = value;
                if (Peer != null && Peer.IsHost) Peer.AcceptingClients = !value;
            }
        }
        private bool matchFinished;

        // 판이 시작되었다. 호스트는 이때부터 상대가 나가도 판을 이어 가고 재접속을 기다린다.
        public bool MatchInProgress { get; set; }

        public event Action Connected;
        public event Action<string> Disconnected;
        // 호스트만: 판 도중 상대가 나갔다. 연결은 유지되고 다시 들어오면 ClientReady가 온다.
        public event Action<string> RemoteLeft;

        // Domain Reload를 끈 상태에서도 이전 플레이의 값이 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            PendingStatus = null;
            LastHostAddress = null;
        }

        public static NetworkSession GetOrCreate()
        {
            if (Instance != null) return Instance;

            var go = new GameObject(nameof(NetworkSession));
            DontDestroyOnLoad(go);
            return go.AddComponent<NetworkSession>();
        }

        private void Awake()
        {
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

#if UNITY_EDITOR
        // 플레이 중 코드가 다시 컴파일되면 OnDestroy 없이 도메인이 내려가, 소켓과 수신 스레드가 남는다.
        private void OnEnable() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Close;
        private void OnDisable() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Close;
#endif

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Close();
            if (Instance == this) Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => loadingGame = false;

        public void StartSolo(PlayerCharacter character)
        {
            Mode = SessionMode.Solo;
            SoloCharacter = character;
            LoadGameScene();
        }

        // 실패하면 이유를 돌려준다.
        public string StartHost(uint contentHash)
        {
            // UDP와 TCP를 같은 포트 번호로 연다. 둘 중 하나라도 사용 중이면 실패다.
            UdpTransport transport = null;
            NetPeer peer;
            try
            {
                transport = new UdpTransport(NetPeer.DefaultPort);
                peer = NetPeer.Host(transport, contentHash);
            }
            catch (SocketException)
            {
                transport?.Dispose();
                return $"PORT {NetPeer.DefaultPort} IS IN USE";
            }

            Mode = SessionMode.Host;
            AttachPeer(peer);
            return null;
        }

        public string StartClient(string address, uint contentHash)
        {
            if (!TryParseIpv4(address, out var ip)) return "INVALID IP ADDRESS";

            UdpTransport transport = null;
            NetPeer peer;
            try
            {
                transport = new UdpTransport(0);
                peer = NetPeer.Client(transport, contentHash, new IPEndPoint(ip, NetPeer.DefaultPort));
            }
            catch (SocketException)
            {
                transport?.Dispose();
                return "CANNOT OPEN NETWORK SOCKET";
            }

            Mode = SessionMode.Client;
            LastHostAddress = address;
            AttachPeer(peer);
            return null;
        }

        // IPAddress.TryParse는 "1"을 0.0.0.1로 읽고 IPv6도 받는다. 소켓이 IPv4 전용이라 그런 입력은 응답 없음으로만 끝난다.
        private static bool TryParseIpv4(string address, out IPAddress ip)
        {
            ip = null;
            return address.Split('.').Length == Ipv4PartCount
                && IPAddress.TryParse(address, out ip)
                && ip.AddressFamily == AddressFamily.InterNetwork;
        }

        // 연결을 끊고 처음 상태로 돌아간다. 상대에게는 NetPeer가 알린다.
        public void Close()
        {
            Peer?.Dispose();
            Peer = null;
            Mode = SessionMode.None;
            matchFinished = false;
            MatchInProgress = false;
            bufferedReliable.Clear();
        }

        // 게임 씬이 준비되면 부른다. 씬을 불러오는 동안 받아 둔 신뢰성 메시지를 순서대로 넘긴다.
        public void SetHandlers(Action<byte[]> reliable, Action<byte[]> unreliable)
        {
            reliableHandler = reliable;
            unreliableHandler = unreliable;
            while (reliableHandler != null && bufferedReliable.Count > 0) reliableHandler(bufferedReliable.Dequeue());
        }

        private void AttachPeer(NetPeer peer)
        {
            Peer = peer;
            peer.Connected += OnPeerConnected;
            peer.Disconnected += OnPeerDisconnected;
            peer.RemoteLeft += OnRemoteLeft;
            peer.ReliableReceived += OnReliableReceived;
            peer.UnreliableReceived += payload => unreliableHandler?.Invoke(payload);
        }

        private void OnReliableReceived(byte[] payload)
        {
            if (reliableHandler != null) reliableHandler(payload);
            else bufferedReliable.Enqueue(payload);
        }

        // 씬을 불러오는 동안에도 Update가 돌아 하트비트가 끊기지 않도록 비동기로 불러온다.
        // 호스트가 판 도중 재접속을 받으면 이미 게임 씬에 있으므로 씬을 다시 불러오지 않는다.
        private void OnPeerConnected()
        {
            Connected?.Invoke();
            if (!InGameScene) LoadGameScene();
        }

        private bool InGameScene => loadingGame || SceneManager.GetActiveScene().name != MenuSceneName;

        // 판이 시작되기 전(씬을 불러오는 중)에 나가면 판을 이어 갈 수 없으므로 예전처럼 시작 화면으로 돌아간다.
        private void OnRemoteLeft(string reason)
        {
            if (MatchInProgress) RemoteLeft?.Invoke(reason);
            else OnPeerDisconnected(reason);
        }

        private void LoadGameScene()
        {
            if (loadingGame) return;

            loadingGame = true;
            SceneManager.LoadSceneAsync(GameSceneName);
        }

        private void OnPeerDisconnected(string reason)
        {
            bool inGame = InGameScene;
            bool stayOnResults = MatchFinished;
            // 클라이언트가 판 도중 끊겼다면 호스트가 판을 이어 가고 있으므로 다시 들어올 수 있다.
            bool canRejoin = Mode == SessionMode.Client && MatchInProgress && !MatchFinished;
            Close();
            Disconnected?.Invoke(reason);

            // 메뉴에서 접속에 실패한 경우에는 창이 이미 떠 있으므로 문구만 바꾸면 된다.
            if (!inGame || stayOnResults) return;
            PendingStatus = canRejoin ? reason + RejoinHint : reason;
            SceneManager.LoadScene(MenuSceneName);
        }

        private void Update()
        {
            Peer?.Update(Time.unscaledTimeAsDouble);
        }
    }
}
