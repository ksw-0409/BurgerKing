using System.Collections.Generic;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 다시 들어온 플레이어를 놓을 자리를 찾는다. 원하는 자리가 다른 플레이어나 벽과 겹치면 가까운 빈자리로 옮긴다.
    public static class SpawnPlacement
    {
        private const int PointsPerRing = 8;   // 첫 고리의 후보 수. 바깥 고리일수록 둘레에 비례해 늘린다

        private static readonly List<Collider2D> Hits = new List<Collider2D>();

        public static Vector2 FindFree(Vector2 desired, KitchenSettings settings) =>
            FindFree(desired, settings.rejoinClearance, settings.rejoinSearchStep, settings.rejoinSearchRings);

        // 안쪽 고리부터 살펴 가장 가까운 빈자리를 고른다. 하나도 없으면 원하는 자리를 그대로 돌려준다.
        public static Vector2 FindFree(Vector2 desired, float clearance, float step, int rings)
        {
            if (IsFree(desired, clearance)) return desired;

            for (int ring = 1; ring <= rings; ring++)
            {
                float radius = step * ring;
                int count = PointsPerRing * ring;
                for (int i = 0; i < count; i++)
                {
                    float angle = 2f * Mathf.PI * i / count;
                    Vector2 candidate = desired + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    if (IsFree(candidate, clearance)) return candidate;
                }
            }
            return desired;
        }

        // 트리거(상호작용 범위 등)는 서 있어도 되므로 막힌 것으로 보지 않는다.
        private static bool IsFree(Vector2 point, float clearance)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            Hits.Clear();
            return Physics2D.OverlapCircle(point, clearance, filter, Hits) == 0;
        }
    }
}
