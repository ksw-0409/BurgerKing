using System.Collections.Generic;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Kitchen
{
    // 주문에 따라다니는 레시피 정보. StackRecipe(ScriptableObject)를 복사해 둔 순수 데이터라 상태 쪽이 유니티에 의존하지 않는다.
    public class RecipeInfo
    {
        public string Name { get; }
        public IReadOnlyList<IngredientType> Ingredients { get; }
        private readonly int[] prices;   // BurgerGrade 순서(D~S)

        public RecipeInfo(string name, IList<IngredientType> ingredients, int[] pricesDtoS)
        {
            Name = name;
            var copy = new IngredientType[ingredients.Count];
            ingredients.CopyTo(copy, 0);
            Ingredients = copy;
            prices = pricesDtoS;
        }

        public int PriceOf(BurgerGrade grade) => prices != null && (int)grade < prices.Length ? prices[(int)grade] : 0;

        public static RecipeInfo From(StackRecipe recipe) => new RecipeInfo(
            recipe.DisplayName, recipe.ingredients,
            new[] { recipe.PriceOf(BurgerGrade.D), recipe.PriceOf(BurgerGrade.C), recipe.PriceOf(BurgerGrade.B),
                    recipe.PriceOf(BurgerGrade.A), recipe.PriceOf(BurgerGrade.S) });

        // 메뉴가 비어 있을 때 쓰는 기본 레시피
        public static RecipeInfo Fallback() => new RecipeInfo("기본 버거",
            new[] { IngredientType.Pickle, IngredientType.Patty, IngredientType.Lettuce,
                    IngredientType.Onion, IngredientType.Cheese, IngredientType.Sauce },
            new[] { 8, 12, 16, 20, 25 });
    }
}
