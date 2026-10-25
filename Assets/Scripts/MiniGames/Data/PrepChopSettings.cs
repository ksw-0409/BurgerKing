using UnityEngine;

namespace BurgerCoop.MiniGames
{
    [CreateAssetMenu(menuName = "BurgerCoop/MiniGames/Prep Chop Settings", fileName = "PrepChopSettings")]
    public class PrepChopSettings : ScriptableObject
    {
        [Tooltip("SetServings로 따로 넘기지 않았을 때 다지는 인분 수 (테스트용)")]
        [Min(1)] public int defaultServings = 4;

        [Tooltip("1인분을 다지는 데 필요한 Space 횟수. 클수록 오래 연타해야 한다")]
        [Min(1)] public int pressesPerServing = 8;

        [Tooltip("다 다진 뒤 완료 이벤트를 보내기까지의 여운 (초)")]
        [Min(0f)] public float finishHold = 0.4f;
    }
}
