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
                case IngredientType.Ketchup: return "케첩";
                case IngredientType.Mustard: return "머스타드";
                case IngredientType.TopBun: return "윗빵";
                default: return type.ToString();
            }
        }

        // 레시피(쌓는 순서)에 넣을 수 있는 재료인지. 윗빵은 모든 버거 공통 마무리라 레시피에 넣지 않는다.
        public static bool IsRecipeIngredient(IngredientType type) => type != IngredientType.TopBun;

        public static Color ColorOf(IngredientType type)
        {
            switch (type)
            {
                case IngredientType.Pickle: return new Color(0.35f, 0.55f, 0.20f);
                case IngredientType.Patty: return new Color(0.45f, 0.25f, 0.12f);
                case IngredientType.Lettuce: return new Color(0.55f, 0.85f, 0.35f);
                case IngredientType.Onion: return new Color(0.85f, 0.72f, 0.90f);
                case IngredientType.Cheese: return new Color(1.00f, 0.80f, 0.15f);
                case IngredientType.Ketchup: return new Color(0.85f, 0.20f, 0.15f);
                case IngredientType.Mustard: return new Color(0.80f, 0.65f, 0.05f);
                case IngredientType.TopBun: return new Color(0.87f, 0.64f, 0.32f);
                default: return Color.gray;
            }
        }
    }
}
