namespace BurgerCoop.Core
{
    // 호스트가 클라이언트에게 보내는 주방 전체 상태. 레시피는 메뉴 번호만 담는다 (양쪽 메뉴가 같은지는 접속 때 확인).
    public class KitchenSnapshot
    {
        public int Money;
        public int CleanPlates;
        public int DirtyPlates;
        public int PrepServings;
        public int ServedCount;
        public int[] Tickets;
        public OrderSnapshot[] Orders;
    }

    public class OrderSnapshot
    {
        public int Id;
        public int MenuIndex;
        public int[] Stars;
        public bool[] Claimed;
        public bool PlateReserved;
        public bool PrepReserved;
    }
}
