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

        public KitchenState State { get; private set; }
        public KitchenRules Rules { get; private set; }
        public IKitchenCommands Commands { get; private set; }
        public bool MatchRunning => matchRunning;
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

        // 미니게임 옆에 띄울 주문서가 바뀌었다 (null이면 닫기). 옆 주문서 패널이 구독
        public event Action<Order, SideOrderStyle> SideOrderChanged;
        public void SetSideOrder(Order order, SideOrderStyle style = SideOrderStyle.Label) => SideOrderChanged?.Invoke(order, style);

        // 서빙했다 (계산서 팝업이 구독)
        public event Action<ServeResult, PlayerAvatar> ServedBy;
        public void NotifyServed(ServeResult result, PlayerAvatar player) => ServedBy?.Invoke(result, player);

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
                                     settings.maxPrepServings, settings.startPrepServings, settings.maxActiveOrders);
            Rules = new KitchenRules(State);
            random = settings.randomSeed == 0 ? new System.Random() : new System.Random(settings.randomSeed);
            orderTimer = 0f;

            State.Served += result => Notify(ServedText(result));
        }

        // 판을 시작한다. authority는 이 컴퓨터가 주방 상태의 원본을 갖는지다 (호스트, 혼자 하기).
        public void StartMatch(IKitchenCommands commands, bool authority)
        {
            Commands = commands;
            isAuthority = authority;
            matchRunning = true;

            if (!authority) return;
            orderTimer = 0f;
            for (int i = 0; i < settings.initialOrders; i++) State.TryAddOrder(PickRecipe(), out _);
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
            // 주문 타이머와 랜덤은 원본을 가진 쪽에서만 돈다. 클라이언트는 스냅샷으로 받는다.
            if (!matchRunning || !isAuthority) return;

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
