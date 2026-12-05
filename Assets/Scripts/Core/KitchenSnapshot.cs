using BurgerCoop.Kitchen;

namespace BurgerCoop.Core
{
    // 호스트가 클라이언트에게 보내는 주방 전체 상태. 레시피는 메뉴 번호만 담는다 (양쪽 메뉴가 같은지는 접속 때 확인).
    public class KitchenSnapshot
    {
        public int Money;
        public int CleanPlates;
        public int DirtyPlates;
        public int CleanPlatesOnPass;   // 중앙 접시 전달대
        public int DirtyPlatesOnPass;
        public int ServedCount;
        public ItemStack[] PassSlots;   // 전달대 칸별 물건과 개수
        public bool[] Tray;             // 쌓기대에 놓인 재료. KitchenState.TrayItems 순서
        public ItemStack[] Outputs;     // 조리대 위 결과물. StationId 번호 순서
        public OrderSnapshot[] Orders;
        public HandSnapshot[] Hands;    // 플레이어 번호 순서. 손의 물건도 호스트가 원본을 갖는다
    }

    public class HandSnapshot
    {
        public ItemStack Held;
        public ItemSpot[] Trail;
    }

    public class OrderSnapshot
    {
        public int Id;
        public int MenuIndex;
        public int[] Stars;
        public bool[] Claimed;
        public bool PlateReserved;
        public bool TrayReserved;
    }
}
