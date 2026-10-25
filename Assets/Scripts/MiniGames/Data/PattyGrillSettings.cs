using UnityEngine;

namespace BurgerCoop.MiniGames
{
    [CreateAssetMenu(menuName = "BurgerCoop/MiniGames/Patty Grill Settings", fileName = "PattyGrillSettings")]
    public class PattyGrillSettings : ScriptableObject
    {
        [Tooltip("레시피 굽기가 주어지지 않았을 때(테스트 씬) 쓰는 기본 라운드 수. 주방에서는 레시피 굽기(레어 1 / 미디엄 2 / 웰던 3)를 따른다")]
        [Min(1)] public int rounds = 3;

        [Header("회전 속도")]
        [Tooltip("1라운드 회전 속도 (도/초)")]
        [Min(10f)] public float baseAngularSpeed = 280f;
        [Tooltip("라운드가 올라갈 때마다 속도에 곱해지는 배율")]
        [Min(1f)] public float speedMultiplierPerRound = 1.3f;

        [Header("성공 구간 (각도 기준, 12시 = 0도, 시계방향)")]
        [Range(2f, 90f)] public float zoneHalfWidth = 22f;
        [Tooltip("성공 구간 중앙의 퍼펙트 반폭. 정확도(accuracy)에만 영향")]
        [Range(1f, 90f)] public float perfectHalfWidth = 7f;
        [Tooltip("성공 구간이 시작될 수 있는 가장 이른 각도")]
        [Range(0f, 300f)] public float minZoneStartAngle = 100f;
        [Tooltip("성공 구간 끝과 360도 사이에 반드시 남길 여유 각도")]
        [Range(0f, 60f)] public float endMargin = 10f;

        [Header("연출 타이밍 (초)")]
        [Min(0f)] public float preRoundDelay = 0.05f;
        [Min(0f)] public float roundGap = 0.05f;
        [Min(0f)] public float resultHold = 0.3f;

        private void OnValidate()
        {
            perfectHalfWidth = Mathf.Min(perfectHalfWidth, zoneHalfWidth);
        }
    }
}
