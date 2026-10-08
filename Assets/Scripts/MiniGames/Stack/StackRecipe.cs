using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // 버거 레시피. 아래에서 위로 쌓는 순서. 나중에 주문서 시스템이 같은 형태의 목록을 직접 넘겨줄 수 있다.
    [CreateAssetMenu(menuName = "BurgerCoop/MiniGames/Stack Recipe", fileName = "StackRecipe")]
    public class StackRecipe : ScriptableObject
    {
        public IngredientType[] ingredients =
        {
            IngredientType.Pickle,
            IngredientType.Patty,
            IngredientType.Lettuce,
            IngredientType.Onion,
            IngredientType.Cheese,
            IngredientType.Sauce,
        };
    }
}
