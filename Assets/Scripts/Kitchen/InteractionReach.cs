using BurgerCoop.Core;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 호스트가 비호스트의 요청을 받았을 때, 그 플레이어의 위치에서 요청한 장소나 자리에 손이 닿는지 본다.
    // 요청에는 장소 번호만 실려 오므로, 확인하지 않으면 주방 어디서든 모든 장소를 쓸 수 있다.
    // 같은 종류가 여러 개면(야채 창고 두 칸) 하나라도 닿으면 된다.
    public static class InteractionReach
    {
        public static bool ReachesStation(StationId station, Vector2 from, float range)
        {
            foreach (var each in Station.All)
                if (each.Id == station && Within(each.transform.position, from, range)) return true;
            return false;
        }

        // storageItem은 창고 요청(spot이 Storage)일 때 꺼내려는 물건이다.
        public static bool ReachesSpot(ItemSpot spot, CarryItem storageItem, Vector2 from, float range)
        {
            foreach (var each in ItemSpots.All)
                if (each.Serves(spot, storageItem) && Within(each.transform.position, from, range)) return true;
            return false;
        }

        private static bool Within(Vector2 target, Vector2 from, float range) =>
            (target - from).sqrMagnitude <= range * range;
    }
}
