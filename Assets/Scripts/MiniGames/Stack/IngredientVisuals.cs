using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // 재료의 한글 이름과 대표 색. 인스펙터(에디터)와 주문서가 같이 쓴다.
    public static class IngredientVisuals
    {
        public static string NameOf(IngredientType type)
        {
            switch (type)
            {
                case IngredientType.Pickle: return "피클";
                case IngredientType.Patty: return "패티";
                case IngredientType.Lettuce: return "양상추";
                case IngredientType.Onion: return "양파";
                case IngredientType.Cheese: return "치즈";
                case IngredientType.Sauce: return "소스";
                default: return type.ToString();
            }
        }

        public static Color ColorOf(IngredientType type)
        {
            switch (type)
            {
                case IngredientType.Pickle: return new Color(0.35f, 0.55f, 0.20f);
                case IngredientType.Patty: return new Color(0.45f, 0.25f, 0.12f);
                case IngredientType.Lettuce: return new Color(0.55f, 0.85f, 0.35f);
                case IngredientType.Onion: return new Color(0.85f, 0.72f, 0.90f);
                case IngredientType.Cheese: return new Color(1.00f, 0.80f, 0.15f);
                case IngredientType.Sauce: return new Color(0.85f, 0.20f, 0.15f);
                default: return Color.gray;
            }
        }
    }
}
