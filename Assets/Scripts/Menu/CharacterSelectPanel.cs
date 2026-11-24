using BurgerCoop.Kitchen;
using BurgerCoop.Network;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Menu
{
    // 혼자 하기의 캐릭터 선택 창. 남/여 중 하나를 누르면 그 캐릭터로 바로 게임을 시작한다.
    public class CharacterSelectPanel : MonoBehaviour
    {
        [SerializeField] private Button boyButton;
        [SerializeField] private Button girlButton;
        [SerializeField] private Button closeButton;

        private void Awake()
        {
            boyButton.onClick.AddListener(() => StartSolo(PlayerCharacter.Boy));
            girlButton.onClick.AddListener(() => StartSolo(PlayerCharacter.Girl));
            closeButton.onClick.AddListener(() => gameObject.SetActive(false));
        }

        public void Open() => gameObject.SetActive(true);

        private static void StartSolo(PlayerCharacter character) =>
            NetworkSession.GetOrCreate().StartSolo(character);
    }
}
