using BurgerCoop.Core;
using BurgerCoop.MiniGames;
using UnityEngine;
using UnityEngine.Serialization;

namespace BurgerCoop.Kitchen
{
    [CreateAssetMenu(menuName = "BurgerCoop/Kitchen/Kitchen Settings", fileName = "KitchenSettings")]
    public class KitchenSettings : ScriptableObject
    {
        [Header("판")]
        [Tooltip("한 판의 제한 시간 (초). 끝나면 영업을 마치고 결과창을 띄운다")]
        [Min(5f)] public float matchDurationSeconds = 180f;
        [Tooltip("이 골드 이상 벌면 해당 가게 등급 (나머지는 D)")]
        [Min(0)] public int minGoldForS = 300;
        [Min(0)] public int minGoldForA = 220;
        [Min(0)] public int minGoldForB = 150;
        [Min(0)] public int minGoldForC = 80;

        [Header("접시 (병목)")]
        [Min(0)] public int startCleanPlates = 4;

        [Header("중앙 전달대 (병목)")]
        [Tooltip("가운데 기둥 전달대의 칸 수. 칸마다 물건 1개를 놓는다. 씬의 PassSlot 수와 맞춘다")]
        [Range(1, 8)] public int passSlotCount = 2;

        [Header("패티 굽기")]
        [Tooltip("이 별 수보다 적게 구우면 패티를 버리고 고기를 다시 가져와 새로 구워야 한다")]
        [Range(0, 3)] public int minPattyStars = 2;

        [Header("손님 주문")]
        [Tooltip("새 주문이 생기는 간격 (초). 주문이 가득 차 있는 동안은 세지 않는다")]
        [FormerlySerializedAs("ticketInterval")]
        [Min(1f)] public float orderInterval = 5f;
        [Tooltip("주문이 최대 몇 개까지 쌓이는지 (진행 중 포함). 주방 상태 전체가 패킷 하나에 들어가도록 상한을 둔다")]
        [Range(1, 64)] public int maxActiveOrders = 4;
        [Tooltip("판이 시작되자마자 생기는 주문 수")]
        [FormerlySerializedAs("initialTickets")]
        [Min(0)] public int initialOrders = 1;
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

        [Header("재접속 배치 (2인 협동)")]
        [Tooltip("다시 들어온 플레이어를 놓을 자리에 비어 있어야 하는 반지름 (월드 단위). 캐릭터 충돌체(0.4)보다 조금 크게 둔다")]
        [Min(0.1f)] public float rejoinClearance = 0.45f;
        [Tooltip("마지막 위치가 막혀 있으면 이 간격으로 바깥쪽 고리를 넓혀 가며 빈자리를 찾는다 (월드 단위)")]
        [Min(0.1f)] public float rejoinSearchStep = 0.5f;
        [Tooltip("빈자리를 찾을 고리 수. 다 막혀 있으면 마지막 위치에 그대로 놓는다")]
        [Range(1, 16)] public int rejoinSearchRings = 6;

        [Header("입력 보호 (Space가 겹치는 문제 방지)")]
        [Tooltip("미니게임이 시작된 뒤 이 시간 동안은 미니게임이 Space 입력을 무시한다")]
        [Min(0f)] public float minigameInputGuard = 0.25f;
        [Tooltip("미니게임이 끝난 뒤 이 시간 동안은 새 상호작용을 받지 않는다")]
        [Min(0f)] public float interactCooldown = 0.25f;

        [Header("미니게임 최소 소요 시간 (부정 결과 검증, 초)")]
        [Tooltip("미니게임을 연 뒤 이보다 빨리 온 결과는 버린다. 사람이 낼 수 없는 속도만 걸러내도록 짧게 둔다. 0이면 검사하지 않는다")]
        [Min(0f)] public float minBunSeconds = 0.1f;
        [Min(0f)] public float minPattySeconds = 0.5f;
        [Min(0f)] public float minStackSeconds = 0.5f;
        [Min(0f)] public float minPrepSeconds = 0.2f;
        [Tooltip("설거지는 닦은 접시 한 장마다 이만큼")]
        [Min(0f)] public float minDishSecondsPerPlate = 0.1f;

        public MatchGradeRules ToMatchGrades() =>
            new MatchGradeRules(minGoldForS, minGoldForA, minGoldForB, minGoldForC);

        public MiniGameLimits ToMiniGameLimits() => new MiniGameLimits
        {
            BunSeconds = minBunSeconds,
            PattySeconds = minPattySeconds,
            StackSeconds = minStackSeconds,
            PrepSeconds = minPrepSeconds,
            DishSecondsPerPlate = minDishSecondsPerPlate,
        };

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

            Add(passSlotCount);
            Add(minPattyStars);
            Add(maxActiveOrders);
            Add(Mathf.RoundToInt(matchDurationSeconds));   // 양쪽 화면의 남은 시간이 같도록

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
            minGoldForA = Mathf.Min(minGoldForA, minGoldForS);
            minGoldForB = Mathf.Min(minGoldForB, minGoldForA);
            minGoldForC = Mathf.Min(minGoldForC, minGoldForB);
        }
    }
}
