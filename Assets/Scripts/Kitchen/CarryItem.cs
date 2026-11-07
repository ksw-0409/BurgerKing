namespace BurgerCoop.Kitchen
{
    // 플레이어가 손에 들고 다니는 물건. 위치 메시지와 스냅샷에 한 바이트로 실리므로 값을 바꾸지 말고 뒤에 추가한다.
    public enum CarryItem : byte
    {
        None = 0,
        Bun = 1,
        Meat = 2,
        Veggie = 3,
        CutBun = 4,          // 번 자르기 결과
        ChoppedVeggie = 5,   // 다지기 결과
        CookedPatty = 6,     // 패티 굽기 결과
        Burger = 7,          // 쌓기 결과. 들고 가야 서빙할 수 있다
        DirtyPlate = 8,      // 서빙하면 반환구에 쌓인다. 여러 장을 한 번에 든다
        CleanPlate = 9,      // 설거지 결과. 쌓기대에 놓아 쌓기에 쓴다
    }

    // 화면에 보일 물건 이름 (HUD 안내, 규칙의 안내 문구). 규칙에서도 쓰므로 Unity에 의존하지 않는다.
    public static class CarryItemNames
    {
        public static string Of(CarryItem item)
        {
            switch (item)
            {
                case CarryItem.CutBun: return "CUT BUN";
                case CarryItem.ChoppedVeggie: return "CHOPPED VEGGIES";
                case CarryItem.CookedPatty: return "PATTY";
                case CarryItem.DirtyPlate: return "DIRTY PLATES";
                case CarryItem.CleanPlate: return "CLEAN PLATES";
                default: return item.ToString().ToUpper();
            }
        }

        // 여러 개를 한 번에 들고 옮길 수 있는 물건 (접시). 나머지는 한 번에 1개만 든다.
        public static bool IsStackable(CarryItem item) => item == CarryItem.DirtyPlate || item == CarryItem.CleanPlate;

        // "3 CLEAN PLATES"처럼 개수를 붙인 이름. 1개씩만 드는 물건은 이름만 쓴다.
        public static string WithCount(CarryItem item, int count) =>
            IsStackable(item) ? $"{count} {Of(item)}" : Of(item);
    }

    // 한 자리에 놓인 물건과 개수. 접시만 2개 이상이 될 수 있다.
    public struct ItemStack
    {
        public CarryItem Item;
        public int Count;

        public static readonly ItemStack Empty = new ItemStack { Item = CarryItem.None, Count = 0 };

        public bool IsEmpty => Item == CarryItem.None || Count <= 0;

        public ItemStack(CarryItem item, int count)
        {
            Item = count > 0 ? item : CarryItem.None;
            Count = Item == CarryItem.None ? 0 : count;
        }
    }
}
