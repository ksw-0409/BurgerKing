using BurgerCoop.Kitchen;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // 버거 레시피. 쌓는 순서(아래→위) / 이름 / 등급별 가격 / 주문 가중치를 담는다.
    // 재료 순서는 인스펙터의 재료 버튼을 차례로 클릭해서 쌓는다 (Editor/StackRecipeEditor).
    [CreateAssetMenu(menuName = "BurgerCoop/MiniGames/Stack Recipe", fileName = "StackRecipe")]
    public class StackRecipe : ScriptableObject
    {
        [Header("정보")]
        public string displayName = "새 버거";

        [Tooltip("주문서에서 이 레시피가 뽑힐 상대적 확률. 0이면 나오지 않는다")]
        [Min(0f)] public float orderWeight = 1f;

        [Header("패티 굽기")]
        [Tooltip("레어 = 1번, 미디엄 = 2번, 웰던 = 3번 굽는다")]
        public PattyDoneness doneness = PattyDoneness.Medium;

        [Header("등급별 가격")]
        [Min(0)] public int priceD = 8;
        [Min(0)] public int priceC = 12;
        [Min(0)] public int priceB = 16;
        [Min(0)] public int priceA = 20;
        [Min(0)] public int priceS = 25;

        [Header("쌓는 순서 (아래 → 위)")]
        public IngredientType[] ingredients =
        {
            IngredientType.Pickle,
            IngredientType.Patty,
            IngredientType.Lettuce,
            IngredientType.Onion,
            IngredientType.Cheese,
            IngredientType.Ketchup,
        };

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

        public int PriceOf(BurgerGrade grade)
        {
            switch (grade)
            {
                case BurgerGrade.S: return priceS;
                case BurgerGrade.A: return priceA;
                case BurgerGrade.B: return priceB;
                case BurgerGrade.C: return priceC;
                default: return priceD;
            }
        }
    }
}
