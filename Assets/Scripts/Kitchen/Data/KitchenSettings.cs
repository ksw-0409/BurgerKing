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

        [Header("요청 응답 (2인 협동)")]
        [Tooltip("클라이언트가 상호작용, 물건 요청의 응답을 기다리는 최대 시간(초). 지나면 거절로 보고 다시 상호작용할 수 있게 한다. " +
                 "너무 짧으면 느린 연결에서 호스트가 수락한 요청을 클라이언트가 거절로 처리해 손의 물건이 어긋날 수 있다")]
        [Min(1f)] public float requestTimeoutSeconds = 5f;

        [Header("이동 검증 (2인 협동: 호스트가 비호스트의 위치와 상호작용 거리를 확인한다)")]
        [Tooltip("캐릭터가 갈 수 있는 영역의 왼쪽 아래 (월드 좌표). 이 밖의 위치는 거부한다")]
        public Vector2 moveAreaMin = new Vector2(-10f, -5.625f);
        [Tooltip("캐릭터가 갈 수 있는 영역의 오른쪽 위 (월드 좌표)")]
        public Vector2 moveAreaMax = new Vector2(10f, 5.625f);
        [Tooltip("이동 속도에 곱하는 여유. 물리 엔진이 겹침을 풀며 캐릭터를 조금 더 밀어내는 몫")]
        [Min(1f)] public float moveSpeedTolerance = 1.25f;
        [Tooltip("속도를 넘어 순간적으로 더 움직여도 봐주는 거리 (월드 단위). 이만큼까지 모아 두었다가 쓰고 초당 이만큼 다시 찬다. " +
                 "그래서 계속 빨리 달리면 초당 이 값만큼만 더 갈 수 있다")]
        [Min(0f)] public float moveSlack = 0.5f;
        [Tooltip("상대 시계가 호스트 시계보다 앞서도 되는 시간 (초). 전송 지연이 갑자기 줄어든 몫이다. " +
                 "시계를 빨리 돌려 이동 허용 거리를 늘리는 것을 막는다")]
        [Min(0.1f)] public float moveClockTolerance = 1f;
        [Tooltip("지연이 크게 튀었다가 돌아왔을 때 시계 기준을 되돌리는 속도 (초당 초). 이보다 느리게 빨라지는 시계는 잡지 못한다")]
        [Range(0f, 0.5f)] public float moveClockRecovery = 0.1f;
        [Tooltip("상호작용 거리에 더 봐주는 거리 (월드 단위). 호스트가 아는 상대 위치는 전송 지연만큼 늦기 때문이다")]
        [Min(0f)] public float interactRangeTolerance = 1f;
        [Tooltip("이 시간(초) 안에 이동/거리 위반이 아래 횟수만큼 쌓이면 비정상 접근으로 알린다")]
        [Min(0.5f)] public float moveViolationWindow = 3f;
        [Min(1)] public int moveViolationLimit = 5;

        [Header("결과 검증 (2인 협동: 호스트가 비호스트의 입력 기록을 다시 계산한다)")]
        [Tooltip("등장/결과/퇴장 연출과 왕복 지연을 합친 여유 (초). 결과가 기록의 플레이 시간보다 이보다 더 늦게 오면 거부한다")]
        [Min(0f)] public float verifyBaseOverhead = 6f;
        [Tooltip("라운드마다 더 주는 여유 (초). 패티의 라운드 사이 연출 몫")]
        [Min(0f)] public float verifyOverheadPerRound = 2.5f;
        [Tooltip("설거지 기록에서 인정하는 최대 프레임 수 (초당). 프레임을 부풀려 문지른 거리를 늘리는 것을 막는다")]
        [Min(30f)] public float verifyMaxFps = 300f;
        [Tooltip("재료 손질의 칼질 사이 최소 간격 (초). 사람 손으로 불가능한 연타를 거부한다")]
        [Min(0f)] public float verifyMinChopInterval = 0.03f;
        [Tooltip("번, 패티 재현에서 봐주는 시각 오차 (초). 프레임마다 Tick한 값과 한 번에 Tick한 값의 부동소수점 차이 몫")]
        [Min(0f)] public float verifyTimeTolerance = 0.002f;
        [Tooltip("재현 검증에 쓰는 미니게임 설정 에셋 (번, 패티, 쌓기, 설거지, 손질). 접속 해시에 넣어 양쪽 값이 다르면 접속을 거절한다")]
        public ScriptableObject[] miniGameSettings;

        public MatchGradeRules ToMatchGrades() =>
            new MatchGradeRules(minGoldForS, minGoldForA, minGoldForB, minGoldForC);

        public PricingRules ToPricing() =>
            new PricingRules(basePrice, pricePerStar, minStarsForS, minStarsForA, minStarsForB, minStarsForC);

        // 접속 때 양쪽 데이터가 같은지 확인하는 값. 메뉴와, 클라이언트의 복사본이 프롬프트 판단에 쓰는 한도를 담는다.
        // 미니게임 설정도 넣는다. 다르면 정상 클라이언트의 결과가 재현 검증에서 조작으로 오인되기 때문이다.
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
            // 호스트가 자기 값으로 비호스트의 이동 속도와 상호작용 거리를 검증하므로 양쪽 값이 같아야 한다
            Add(Mathf.RoundToInt(playerSpeed * 100f));
            Add(Mathf.RoundToInt(interactRange * 100f));

            foreach (var recipe in menu ?? System.Array.Empty<StackRecipe>())
            {
                foreach (char c in recipe.DisplayName) Add(c);
                Add((int)recipe.doneness);
                foreach (var ingredient in recipe.ingredients) Add((int)ingredient);
            }

            // 필드를 하나씩 나열하지 않으려고 직렬화한 글자로 더한다. 같은 Unity 버전이면 양쪽 결과가 같다.
            foreach (var miniGame in miniGameSettings ?? System.Array.Empty<ScriptableObject>())
            {
                if (miniGame == null) continue;
                foreach (char c in JsonUtility.ToJson(miniGame)) Add(c);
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
