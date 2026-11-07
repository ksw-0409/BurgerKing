using System;

namespace BurgerCoop.Core
{
    // 물건이 거쳐 온 자리 목록 (오래된 것부터). Esc로 내려놓으면 가장 최근 자리부터 되돌려 보고,
    // 그 자리가 막혀 있으면 그 이전 자리로 보낸다. 창고(ItemSpot.Storage)까지 가면 항상 돌아간다.
    public static class ItemTrail
    {
        // 메시지 1바이트 길이에 들어가고, 실제로는 창고 -> 전달대 -> 손 정도라 넉넉하다
        public const int MaxLength = 8;

        public static readonly ItemSpot[] Empty = Array.Empty<ItemSpot>();

        // spot에 놓일 때 그 자리가 기억할 이전 자취. 같은 자리를 다시 거쳤으면 처음 거친 곳 앞까지만 남겨 고리를 없앤다.
        public static ItemSpot[] Before(ItemSpot[] trail, ItemSpot spot)
        {
            if (trail == null) return Empty;
            int cut = Array.IndexOf(trail, spot);
            int length = cut >= 0 ? cut : trail.Length;
            var result = new ItemSpot[length];
            Array.Copy(trail, result, length);
            return result;
        }

        // spot에서 집었을 때 손이 기억할 자취: 그 자리의 이전 자취 뒤에 spot을 붙인다. 너무 길면 오래된 것부터 버린다.
        public static ItemSpot[] Then(ItemSpot[] trail, ItemSpot spot)
        {
            ItemSpot[] before = Before(trail, spot);
            int keep = Math.Min(before.Length, MaxLength - 1);
            var result = new ItemSpot[keep + 1];
            Array.Copy(before, before.Length - keep, result, 0, keep);
            result[keep] = spot;
            return result;
        }

        // trail의 앞 count개
        public static ItemSpot[] Take(ItemSpot[] trail, int count)
        {
            var result = new ItemSpot[count];
            Array.Copy(trail, result, count);
            return result;
        }
    }
}
