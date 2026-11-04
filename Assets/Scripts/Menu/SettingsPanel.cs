using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Menu
{
    // 환경설정 창. 바꾸는 즉시 적용하고 저장한다.
    public class SettingsPanel : MonoBehaviour
    {
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Button closeButton;

        private void Awake()
        {
            volumeSlider.onValueChanged.AddListener(value => UserSettings.Volume = value);
            fullscreenToggle.onValueChanged.AddListener(value => Screen.fullScreen = value);
            closeButton.onClick.AddListener(() => gameObject.SetActive(false));
        }

        private void OnEnable()
        {
            volumeSlider.SetValueWithoutNotify(UserSettings.Volume);
            fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        }

        public void Open() => gameObject.SetActive(true);
    }
}
