using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using BurgerCoop.Kitchen;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Network
{
    // 2인 플레이 창. 방을 만들거나 호스트 IP로 참가한다. 상대와 연결되면 NetworkSession이 게임 씬으로 넘어간다.
    public class NetworkLobbyUI : MonoBehaviour
    {
        private const string DefaultAddress = "127.0.0.1";

        [SerializeField] private KitchenSettings settings;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private InputField addressInput;
        [SerializeField] private Text statusText;

        [Header("네트워크 불량 테스트 (보내는 패킷에 적용)")]
        [SerializeField, Range(0f, 1f)] private float simulatedLoss;
        [SerializeField, Min(0)] private int simulatedDelayMs;

        private NetworkSession session;

        private void Awake()
        {
            hostButton.onClick.AddListener(OnHost);
            joinButton.onClick.AddListener(OnJoin);
            cancelButton.onClick.AddListener(OnCancel);
            closeButton.onClick.AddListener(OnClose);
            addressInput.text = DefaultAddress;
        }

        private void OnEnable()
        {
            session = NetworkSession.GetOrCreate();
            session.Connected += OnConnected;
            session.Disconnected += OnDisconnected;

            SetConnecting(false);
            if (!string.IsNullOrEmpty(NetworkSession.LastHostAddress)) addressInput.text = NetworkSession.LastHostAddress;
            ShowStatus(NetworkSession.PendingStatus ?? "");
            NetworkSession.PendingStatus = null;
        }

        private void OnDisable()
        {
            session.Connected -= OnConnected;
            session.Disconnected -= OnDisconnected;
        }

        public void Open() => gameObject.SetActive(true);

        private void ShowStatus(string text) => statusText.text = text;

        private void OnHost()
        {
            if (!Report(session.StartHost(settings.ComputeContentHash()))) return;
            ShowStatus($"WAITING FOR PLAYER 2...\nYOUR IP: {LocalAddress()}");
        }

        private void OnJoin()
        {
            string address = addressInput.text.Trim();
            if (!Report(session.StartClient(address, settings.ComputeContentHash()))) return;
            ShowStatus($"CONNECTING TO {address}...");
        }

        // 시작 결과를 화면에 반영한다. 성공하면 true.
        private bool Report(string error)
        {
            if (error != null)
            {
                ShowStatus(error);
                return false;
            }

            session.Peer.Transport.SimulatedLoss = simulatedLoss;
            session.Peer.Transport.SimulatedDelayMs = simulatedDelayMs;
            SetConnecting(true);
            return true;
        }

        private void OnCancel()
        {
            session.Close();
            SetConnecting(false);
            ShowStatus("");
        }

        private void OnClose()
        {
            session.Close();
            gameObject.SetActive(false);
        }

        // 씬을 불러오는 중에 나가면 연결 없이 게임 씬이 열리므로 모든 버튼을 막는다.
        private void OnConnected()
        {
            ShowStatus("CONNECTED. STARTING...");
            cancelButton.gameObject.SetActive(false);
            closeButton.interactable = false;
        }

        private void OnDisconnected(string reason)
        {
            SetConnecting(false);
            ShowStatus(reason);
        }

        private void SetConnecting(bool connecting)
        {
            hostButton.interactable = !connecting;
            joinButton.interactable = !connecting;
            addressInput.interactable = !connecting;
            closeButton.interactable = true;
            cancelButton.gameObject.SetActive(connecting);
        }

        // 상대에게 알려 줄 이 컴퓨터의 내부 IPv4 주소. 인터넷 접속은 공인 IP와 포트 포워딩이 따로 필요하다.
        private static string LocalAddress()
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                var properties = adapter.GetIPProperties();
                if (properties.GatewayAddresses.Count == 0) continue;   // 가상 어댑터를 거른다

                foreach (var address in properties.UnicastAddresses)
                    if (address.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address.Address))
                        return address.Address.ToString();
            }
            return DefaultAddress;
        }
    }
}
