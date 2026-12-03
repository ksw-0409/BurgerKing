using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Menu
{
    // 환경설정 창. 바꾸는 즉시 적용하고 저장한다.
    public class SettingsPanel : MonoBehaviour
    {
        private const float WindowAspect = 16f / 9f;   // 기준 해상도 1920x1080과 같은 비율로 창을 연다

        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Button closeButton;

        [Tooltip("창 모드로 바꿀 때 창 높이 (모니터 높이 대비). 연 뒤에는 테두리를 드래그해 크기를 바꿀 수 있다")]
        [SerializeField, Range(0.3f, 1f)] private float windowedScreenFraction = 0.75f;

        private void Awake()
        {
            volumeSlider.onValueChanged.AddListener(value => UserSettings.Volume = value);
            fullscreenToggle.onValueChanged.AddListener(ApplyFullscreen);
            closeButton.onClick.AddListener(() => gameObject.SetActive(false));
        }

        // 창 모드를 모니터 크기 그대로 열면 창이 화면을 덮어 테두리를 잡을 수 없으므로, 모니터보다 작은 16:9 창으로 연다.
        // 창 모드와 크기는 Unity가 다음 실행 때를 위해 기억한다.
        private void ApplyFullscreen(bool fullscreen)
        {
            Resolution display = Screen.currentResolution;
            if (fullscreen)
            {
                Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
                return;
            }

            int height = Mathf.RoundToInt(display.height * windowedScreenFraction);
            int width = Mathf.RoundToInt(height * WindowAspect);
            if (width > display.width)
            {
                width = display.width;
                height = Mathf.RoundToInt(width / WindowAspect);
            }
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
        }

        private void OnEnable()
        {
            volumeSlider.SetValueWithoutNotify(UserSettings.Volume);
            fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        }

        public void Open() => gameObject.SetActive(true);
    }
}
