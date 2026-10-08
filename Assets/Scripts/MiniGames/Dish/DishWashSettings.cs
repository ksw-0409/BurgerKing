using UnityEngine;

namespace BurgerCoop.MiniGames
{
    [CreateAssetMenu(menuName = "BurgerCoop/MiniGames/Dish Wash Settings", fileName = "DishWashSettings")]
    public class DishWashSettings : ScriptableObject
    {
        [Tooltip("SetDirtyPlates로 따로 넘기지 않았을 때 쓰는 접시 수 (테스트용)")]
        [Min(1)] public int defaultDirtyPlates = 8;

        [Header("게이지")]
        [Tooltip("접시 1장이 채우는 게이지 양. 총 게이지 = 접시 수 x 이 값. 클수록 오래 닦아야 한다")]
        [Min(1f)] public float gaugePerPlate = 170f;
        [Tooltip("게이지 1을 채우는 데 필요한 드래그 거리 (기준 해상도 1920x1080 픽셀). 클수록 더 많이 문질러야 한다")]
        [Min(0.1f)] public float distancePerGaugePoint = 15f;
        [Tooltip("한 프레임에 인정하는 최대 드래그 거리. 마우스가 순간이동하거나 프레임이 튈 때 한 번에 닦이는 걸 막는다")]
        [Min(10f)] public float maxStepPerFrame = 120f;

        // 로직이 쓰는 접시 1장 몫의 드래그 거리
        public float WorkPerPlate => gaugePerPlate * distancePerGaugePoint;

        [Header("화면 표시")]
        [Tooltip("설거지통에 한꺼번에 그려주는 최대 접시 수 (그 이상은 숫자로만 표시)")]
        [Min(1)] public int maxVisiblePlates = 30;
        [Min(0f)] public float finishHold = 0.6f;
    }
}
