using UnityEngine;

namespace BurgerCoop.MiniGames
{
    [CreateAssetMenu(menuName = "BurgerCoop/MiniGames/Stack Assembly Settings", fileName = "StackAssemblySettings")]
    public class StackAssemblySettings : ScriptableObject
    {
        [Tooltip("제한 시간(초). 넘으면 그 시점까지 쌓은 것으로 끝난다. 0이면 무제한")]
        [Min(0f)] public float timeLimit = 25f;

        [Header("별 기준: 레시피와의 차이(편집거리)가 이 값 이하면 해당 별")]
        [Min(0)] public int threeStarMaxDistance = 0;
        [Min(0)] public int twoStarMaxDistance = 1;
        [Min(0)] public int oneStarMaxDistance = 2;

        [Tooltip("별 연출이 끝난 뒤 완료 이벤트를 보내기까지의 시간")]
        [Min(0f)] public float resultHold = 0.6f;

        private void OnValidate()
        {
            twoStarMaxDistance = Mathf.Max(twoStarMaxDistance, threeStarMaxDistance);
            oneStarMaxDistance = Mathf.Max(oneStarMaxDistance, twoStarMaxDistance);
        }
    }
}
