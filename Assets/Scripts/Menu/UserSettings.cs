using UnityEngine;

namespace BurgerCoop.Menu
{
    // 플레이어별 설정. 전체 화면 여부는 Unity가 직접 기억하므로 음량만 저장한다.
    public static class UserSettings
    {
        private const string VolumeKey = "settings.volume";
        private const float DefaultVolume = 1f;

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, DefaultVolume);
            set
            {
                float volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, volume);
                PlayerPrefs.Save();
                AudioListener.volume = volume;
            }
        }

        // 환경설정 창을 열지 않아도 저장된 음량이 적용되게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySaved() => AudioListener.volume = Volume;
    }
}
