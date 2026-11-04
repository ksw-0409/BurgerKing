using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    [CreateAssetMenu(menuName = "BurgerCoop/Kitchen/Kitchen Settings", fileName = "KitchenSettings")]
    public class KitchenSettings : ScriptableObject
    {
        [Header("접시 (병목)")]
        [Min(0)] public int startCleanPlates = 4;

        [Header("손질 재료 (병목)")]
        [Tooltip("다진 채소를 최대 몇 인분까지 쌓아 둘 수 있는지. 쌓기 1번에 1인분을 쓴다")]
        [Min(1)] public int maxPrepServings = 4;
        [Tooltip("시작할 때 이미 다져 둔 인분 수")]
        [Min(0)] public int startPrepServings = 2;

        [Header("손님 주문서")]
        [Tooltip("새 주문서가 생기는 간격 (초)")]
        [Min(1f)] public float ticketInterval = 12f;
        [Tooltip("받지 않은 주문서가 최대 몇 장까지 쌓이는지")]
        [Range(1, 64)] public int maxPendingTickets = 3;
        [Tooltip("받아 둔 주문이 최대 몇 개까지 동시에 진행되는지. 주방 상태 전체가 패킷 하나에 들어가도록 상한을 둔다")]
        [Range(1, 64)] public int maxActiveOrders = 32;
        [Tooltip("시작할 때 이미 와 있는 주문서 수")]
        [Min(0)] public int initialTickets = 1;
        [Tooltip("0이면 매번 다른 순서, 0이 아니면 항상 같은 순서 (테스트/동기화용)")]
        public int randomSeed = 0;
        [Tooltip("주문서마다 이 목록에서 레시피를 고른다")]
        public StackRecipe[] menu;

        [Header("가격 (별 합계 0~9)")]
        [Min(0)] public int basePrice = 10;
        [Min(0)] public int pricePerStar = 3;
        [Tooltip("이 별 합계 이상이면 해당 등급")]
        [Range(0, 9)] public int minStarsForS = 9;
        [Range(0, 9)] public int minStarsForA = 7;
        [Range(0, 9)] public int minStarsForB = 5;
        [Range(0, 9)] public int minStarsForC = 3;

        [Header("플레이어")]
        [Min(0.5f)] public float playerSpeed = 6.5f;
        [Tooltip("장소 중심에서 이 거리 안이면 상호작용할 수 있다 (월드 단위)")]
        [Min(0.5f)] public float interactRange = 1.8f;

        [Header("입력 보호 (Space가 겹치는 문제 방지)")]
        [Tooltip("미니게임이 시작된 뒤 이 시간 동안은 미니게임이 Space 입력을 무시한다")]
        [Min(0f)] public float minigameInputGuard = 0.25f;
        [Tooltip("미니게임이 끝난 뒤 이 시간 동안은 새 상호작용을 받지 않는다")]
        [Min(0f)] public float interactCooldown = 0.25f;

        public PricingRules ToPricing() =>
            new PricingRules(basePrice, pricePerStar, minStarsForS, minStarsForA, minStarsForB, minStarsForC);

        // 접속 때 양쪽 데이터가 같은지 확인하는 값. 메뉴와, 클라이언트의 복사본이 프롬프트 판단에 쓰는 한도를 담는다.
        // 프로세스마다 달라지는 string.GetHashCode는 쓸 수 없다.
        public uint ComputeContentHash()
        {
            const uint fnvOffset = 2166136261u;
            const uint fnvPrime = 16777619u;
            uint hash = fnvOffset;

            void Add(int value)
            {
                hash = (hash ^ (uint)value) * fnvPrime;
            }

            Add(maxPrepServings);
            Add(maxPendingTickets);
            Add(maxActiveOrders);

            foreach (var recipe in menu ?? System.Array.Empty<StackRecipe>())
            {
                foreach (char c in recipe.DisplayName) Add(c);
                Add((int)recipe.doneness);
                foreach (var ingredient in recipe.ingredients) Add((int)ingredient);
            }
            return hash;
        }

        private void OnValidate()
        {
            minStarsForA = Mathf.Min(minStarsForA, minStarsForS);
            minStarsForB = Mathf.Min(minStarsForB, minStarsForA);
            minStarsForC = Mathf.Min(minStarsForC, minStarsForB);
        }
    }
}
