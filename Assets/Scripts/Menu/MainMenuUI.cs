using BurgerCoop.Network;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Menu
{
    // 메인 화면. 혼자 하기는 바로 게임 씬으로 가고, 2인 플레이는 연결 창을 거친다.
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private Button twoPlayerButton;
        [SerializeField] private Button singlePlayerButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private NetworkLobbyUI lobby;
        [SerializeField] private SettingsPanel settings;

        private void Awake()
        {
            twoPlayerButton.onClick.AddListener(lobby.Open);
            singlePlayerButton.onClick.AddListener(OnSinglePlayer);
            settingsButton.onClick.AddListener(settings.Open);

            // 게임 중 끊겨 돌아왔다면 이유를 볼 수 있게 연결 창을 연다.
            if (NetworkSession.PendingStatus != null) lobby.Open();
        }

        private void OnSinglePlayer() => NetworkSession.GetOrCreate().StartSolo();
    }
}
