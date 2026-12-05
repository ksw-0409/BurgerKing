using System;
using System.Collections.Generic;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Core
{
    // 한 판의 주방을 총괄하는 싱글톤. KitchenState를 들고 있고, 손님 주문을 일정 간격으로 만든다.
    // 장소/HUD/플레이어는 GameManager.Instance를 통해 상태와 미니게임 프리팹에 접근한다.
    // 다른 스크립트의 Awake보다 먼저 Instance가 잡히도록 실행 순서를 앞당긴다.
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private KitchenSettings settings;
        [SerializeField] private MiniGameSession session;

        [Header("미니게임 프리팹")]
        [SerializeField] private GameObject bunPrefab;
        [SerializeField] private GameObject pattyPrefab;
        [SerializeField] private GameObject stackPrefab;
        [SerializeField] private GameObject dishPrefab;
        [SerializeField] private GameObject prepPrefab;

        private System.Random random;
        private float orderTimer;
        private bool matchRunning;
        private bool isAuthority;
        private float timeLeft;

        public KitchenState State { get; private set; }
        public KitchenRules Rules { get; private set; }
        public IKitchenCommands Commands { get; private set; }
        public bool MatchRunning => matchRunning;
        // 판이 끝나 결과창을 보고 있다. 플레이어는 움직이거나 상호작용할 수 없다.
        public bool MatchOver => Result != null;
        public MatchResult Result { get; private set; }
        // 남은 시간 (초). 클라이언트도 화면 표시용으로 같이 줄지만, 끝내는 판단은 호스트만 한다.
        public float TimeLeft => timeLeft;
        public KitchenSettings Settings => settings;
        public MiniGameSession Session => session;
        public GameObject BunPrefab => bunPrefab;
        public GameObject PattyPrefab => pattyPrefab;
        public GameObject StackPrefab => stackPrefab;
        public GameObject DishPrefab => dishPrefab;
        public GameObject PrepPrefab => prepPrefab;

        // 짧은 안내 문구 (HUD가 구독)
        public event Action<string> Message;
        public void Notify(string text) => Message?.Invoke(text);

        // 연결 끊김, 미니게임 오류, 비정상 접근 같은 시스템 알림 (MessageHud가 구독).
        // Notify의 개발용 영어 문구와 섞이지 않도록 따로 둔다.
        public event Action<AlertKind> AlertRaised;
        public void Alert(AlertKind kind) => AlertRaised?.Invoke(kind);

        // 미니게임 옆에 띄울 주문서가 바뀌었다 (null이면 닫기). 옆 주문서 패널이 구독
        public event Action<Order, SideOrderStyle> SideOrderChanged;
        public void SetSideOrder(Order order, SideOrderStyle style = SideOrderStyle.Label) => SideOrderChanged?.Invoke(order, style);

        // 서빙했다 (계산서 팝업이 구독)
        public event Action<ServeResult, PlayerAvatar> ServedBy;
        public void NotifyServed(ServeResult result, PlayerAvatar player) => ServedBy?.Invoke(result, player);

        // 제한 시간이 끝나 판이 끝났다 (결과창과 네트워크가 구독)
        public event Action<MatchResult> MatchEnded;

        // Domain Reload를 끈 상태(Enter Play Mode Options)에서도 이전 플레이의 Instance가 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("GameManager가 씬에 둘 이상 있어 나중 것을 제거합니다.", this);
                Destroy(gameObject);
                return;
            }
            Instance = this;

            State = new KitchenState(settings.startCleanPlates, settings.ToPricing(),
                                     settings.passSlotCount, settings.maxActiveOrders);
            Rules = new KitchenRules(State, settings.minPattyStars);
            // 비호스트 결과 검증. 호스트 시계는 timeScale과 무관한 실제 시간이다.
            Rules.EnableVerification(BuildVerifiers(), () => Time.realtimeSinceStartupAsDouble);
            random = settings.randomSeed == 0 ? new System.Random() : new System.Random(settings.randomSeed);
            orderTimer = 0f;

            State.Served += result => Notify(ServedText(result));
        }

        // 판을 시작한다. authority는 이 컴퓨터가 주방 상태의 원본을 갖는지다 (호스트, 혼자 하기).
        // startTimeLeft는 클라이언트가 판 도중에 들어올 때 호스트의 남은 시간이다. 음수면 처음부터 시작한다.
        public void StartMatch(IKitchenCommands commands, bool authority, float startTimeLeft = -1f)
        {
            Commands = commands;
            isAuthority = authority;
            matchRunning = true;
            timeLeft = startTimeLeft >= 0f ? Mathf.Min(startTimeLeft, settings.matchDurationSeconds) : settings.matchDurationSeconds;

            if (!authority) return;
            Rules.SetStorageItems(StorageItemsInScene());
            orderTimer = 0f;
            for (int i = 0; i < settings.initialOrders; i++) State.TryAddOrder(PickRecipe(), out _);
        }

        // 창고에서 꺼낼 수 있는 물건은 씬에 놓인 창고 칸이 정한다. 두 쪽 씬은 같다.
        private static IEnumerable<CarryItem> StorageItemsInScene()
        {
            var items = new List<CarryItem>();
            foreach (var storage in ItemStorage.All) items.Add(storage.Item);
            return items;
        }

        public static string ServedText(ServeResult result) =>
            $"SERVED #{result.OrderId}  GRADE {result.Grade}  +{result.Payout}";

        // 호스트가 보낸 메뉴 번호를 레시피로 바꾼다.
        public RecipeInfo ResolveRecipe(int menuIndex)
        {
            var menu = settings.menu;
            bool valid = menu != null && menuIndex >= 0 && menuIndex < menu.Length;
            return valid ? RecipeInfo.From(menu[menuIndex], menuIndex) : RecipeInfo.Fallback();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!matchRunning) return;

            timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);

            // 주문 타이머와 랜덤은 원본을 가진 쪽에서만 돈다. 클라이언트는 스냅샷으로 받는다.
            if (!isAuthority) return;

            if (timeLeft <= 0f)
            {
                EndMatch();
                return;
            }

            // 주문이 가득 차 있는 동안은 세지 않는다. 하나가 빠지면 그때부터 간격만큼 기다려 새 주문이 온다.
            if (!State.HasOrderRoom)
            {
                orderTimer = 0f;
                return;
            }

            orderTimer += Time.deltaTime;
            if (orderTimer < settings.orderInterval) return;

            orderTimer = 0f;
            State.TryAddOrder(PickRecipe(), out _);
        }

        // 호스트(혼자 하기 포함): 영업을 닫고 지금까지 서빙한 버거로 결과를 만든다.
        private void EndMatch()
        {
            State.Close();
            Finish(new MatchResult(State.Money, State.ServedLog, settings.ToMatchGrades()));
        }

        // 클라이언트: 호스트가 보낸 결과로 판을 끝낸다. 자기 시계로는 끝내지 않아 두 화면의 결과가 항상 같다.
        public void ApplyMatchEnd(MatchResult result)
        {
            if (isAuthority || result == null) return;
            State.Close();
            Finish(result);
        }

        private void Finish(MatchResult result)
        {
            if (MatchOver) return;

            matchRunning = false;
            timeLeft = 0f;
            Result = result;
            session.ForceEnd();
            SetSideOrder(null);
            MatchEnded?.Invoke(result);
        }

        // 클라이언트가 띄우는 것과 같은 미니게임 프리팹의 설정으로 재현 검증기를 만든다.
        // 하나라도 읽지 못하면 검증을 끄고(주장한 결과를 그대로 쓴다) 오류를 남긴다.
        private MiniGameVerifierSet BuildVerifiers()
        {
            var bun = bunPrefab != null ? bunPrefab.GetComponent<BunMiniGame>() : null;
            var patty = pattyPrefab != null ? pattyPrefab.GetComponent<PattyMiniGame>() : null;
            var stack = stackPrefab != null ? stackPrefab.GetComponent<StackMiniGame>() : null;
            var dish = dishPrefab != null ? dishPrefab.GetComponent<DishWashMiniGame>() : null;
            var prep = prepPrefab != null ? prepPrefab.GetComponent<PrepChopMiniGame>() : null;
            if (bun?.Settings == null || patty?.Settings == null || stack?.Settings == null || stack.View == null ||
                dish?.Settings == null || prep?.Settings == null)
            {
                Debug.LogError("미니게임 프리팹 설정을 읽지 못해 결과 검증을 끕니다.", this);
                return null;
            }

            float tolerance = settings.verifyTimeTolerance;
            var b = bun.Settings;
            var p = patty.Settings;
            var s = stack.Settings;
            var slotTypes = new IngredientType[stack.View.SlotCount];
            var slotMaxUses = new int[slotTypes.Length];
            for (int i = 0; i < slotTypes.Length; i++)
            {
                slotTypes[i] = stack.View.TypeOf(i);
                slotMaxUses[i] = stack.View.GetMaxUses(i);
            }

            return new MiniGameVerifierSet(new TimeWindow(settings.verifyBaseOverhead, settings.verifyOverheadPerRound))
                .Add(MiniGameType.Bun, new BunVerifier(b.markerSpeed, b.threeStarHalfWidth, b.twoStarHalfWidth,
                    b.oneStarHalfWidth, b.timeLimit, tolerance))
                .Add(MiniGameType.Patty, new PattyVerifier(p.baseAngularSpeed, p.speedMultiplierPerRound, p.zoneHalfWidth,
                    p.perfectHalfWidth, p.minZoneStartAngle, p.endMargin, tolerance))
                .Add(MiniGameType.Stack, new StackVerifier(s.timeLimit, s.threeStarMaxDistance, s.twoStarMaxDistance,
                    s.oneStarMaxDistance, slotTypes, slotMaxUses))
                .Add(MiniGameType.Dish, new DishVerifier(dish.Settings.WorkPerPlate, dish.Settings.maxStepPerFrame,
                    settings.verifyMaxFps, KitchenRules.MaxPlatesPerWash))
                .Add(MiniGameType.Prep, new PrepVerifier(prep.Settings.pressesPerServing, settings.verifyMinChopInterval));
        }

        private RecipeInfo PickRecipe()
        {
            var menu = settings.menu;
            if (menu == null || menu.Length == 0)
            {
                Debug.LogWarning("KitchenSettings.menu가 비어 있어 기본 6재료 레시피를 씁니다.", settings);
                return RecipeInfo.Fallback();
            }

            int index = random.Next(menu.Length);
            return RecipeInfo.From(menu[index], index);
        }
    }
}
