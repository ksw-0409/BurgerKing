using System.Collections.Generic;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Kitchen
{
    // 주문에 따라다니는 레시피 정보. StackRecipe(ScriptableObject)를 복사해 둔 순수 데이터라 상태 쪽이 유니티에 의존하지 않는다.
    public class RecipeInfo
    {
        public string Name { get; }
        public IReadOnlyList<IngredientType> Ingredients { get; }
        public PattyDoneness Doneness { get; }
        public int MenuIndex { get; }    // KitchenSettings.menu 안의 번호. 네트워크로는 이 번호만 보낸다. 메뉴 밖이면 -1
        private readonly int[] prices;   // BurgerGrade 순서(D~S)

        public const int NoMenuIndex = -1;

        public RecipeInfo(string name, IList<IngredientType> ingredients, int[] pricesDtoS,
                          PattyDoneness doneness = PattyDoneness.Medium, int menuIndex = NoMenuIndex)
        {
            Name = name;
            Doneness = doneness;
            MenuIndex = menuIndex;
            var copy = new IngredientType[ingredients.Count];
            ingredients.CopyTo(copy, 0);
            Ingredients = copy;
            prices = pricesDtoS;
        }

        public int PriceOf(BurgerGrade grade) => prices != null && (int)grade < prices.Length ? prices[(int)grade] : 0;

        public static RecipeInfo From(StackRecipe recipe, int menuIndex = NoMenuIndex) => new RecipeInfo(
            recipe.DisplayName, recipe.ingredients,
            new[] { recipe.PriceOf(BurgerGrade.D), recipe.PriceOf(BurgerGrade.C), recipe.PriceOf(BurgerGrade.B),
                    recipe.PriceOf(BurgerGrade.A), recipe.PriceOf(BurgerGrade.S) },
            recipe.doneness, menuIndex);

        // 메뉴가 비어 있을 때 쓰는 기본 레시피
        public static RecipeInfo Fallback() => new RecipeInfo("기본 버거",
            new[] { IngredientType.Pickle, IngredientType.Patty, IngredientType.Lettuce,
                    IngredientType.Onion, IngredientType.Cheese, IngredientType.Ketchup },
            new[] { 8, 12, 16, 20, 25 });
    }
}
