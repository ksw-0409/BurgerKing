namespace BurgerCoop.MiniGames
{
    // 재료를 늘릴 때는 값을 중간에 끼우지 말고 맨 끝에 추가한다 (저장된 에셋의 숫자값이 어긋나지 않게).
    public enum IngredientType
    {
        Pickle = 0,
        Patty = 1,
        Lettuce = 2,
        Onion = 3,
        Cheese = 4,
        Ketchup = 5,
        Mustard = 6,
        TopBun = 7,    // 레시피에 넣지 않는 마무리 재료. 쌓기에서 이걸 덮으면 끝난다
    }
}
