using UnityEngine;

namespace BurgerCoop.MiniGames
{
    [CreateAssetMenu(menuName = "BurgerCoop/MiniGames/Bun Gauge Settings", fileName = "BunGaugeSettings")]
    public class BunGaugeSettings : ScriptableObject
    {
        [Tooltip("마커 속도 (게이지 전체 길이 = 1 기준, 초당)")]
        [Min(0.1f)] public float markerSpeed = 1.7f;

        [Header("중심(0.5) 기준 반폭. 값이 클수록 쉬움")]
        [Range(0.005f, 0.5f)] public float threeStarHalfWidth = 0.04f;
        [Range(0.005f, 0.5f)] public float twoStarHalfWidth = 0.10f;
        [Range(0.005f, 0.5f)] public float oneStarHalfWidth = 0.20f;

        [Tooltip("시작 후 이 시간 안에 입력이 없으면 0별로 종료. 0이면 무제한")]
        [Min(0f)] public float timeLimit = 10f;

        private void OnValidate()
        {
            twoStarHalfWidth = Mathf.Max(twoStarHalfWidth, threeStarHalfWidth);
            oneStarHalfWidth = Mathf.Max(oneStarHalfWidth, twoStarHalfWidth);
        }
    }
}
