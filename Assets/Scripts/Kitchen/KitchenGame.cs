using System;
using System.Collections.Generic;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 한 판의 주방. KitchenState를 들고 있고, 손님 주문서를 일정 간격으로 만든다.
    // 장소/HUD/플레이어는 이 객체를 통해 상태와 미니게임 프리팹에 접근한다.
    public class KitchenGame : MonoBehaviour
    {
        [SerializeField] private KitchenSettings settings;
        [SerializeField] private MiniGameSession session;

        [Header("미니게임 프리팹")]
        [SerializeField] private GameObject bunPrefab;
        [SerializeField] private GameObject pattyPrefab;
        [SerializeField] private GameObject stackPrefab;
        [SerializeField] private GameObject dishPrefab;
        [SerializeField] private GameObject prepPrefab;

        private System.Random random;
        private float ticketTimer;

        public KitchenState State { get; private set; }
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

        // 주문서를 받았다 (주문서 팝업이 구독)
        public event Action<Order, PlayerAvatar> OrderTaken;
        public void NotifyOrderTaken(Order order, PlayerAvatar player) => OrderTaken?.Invoke(order, player);

        // 미니게임 옆에 띄울 주문서가 바뀌었다 (null이면 닫기). 옆 주문서 패널이 구독
        public event Action<Order, SideOrderStyle> SideOrderChanged;
        public void SetSideOrder(Order order, SideOrderStyle style = SideOrderStyle.Label) => SideOrderChanged?.Invoke(order, style);

        // 서빙했다 (계산서 팝업이 구독)
        public event Action<ServeResult, PlayerAvatar> ServedBy;
        public void NotifyServed(ServeResult result, PlayerAvatar player) => ServedBy?.Invoke(result, player);

        private void Awake()
        {
            State = new KitchenState(settings.startCleanPlates, settings.maxPendingTickets, settings.ToPricing(),
                                     settings.maxPrepServings, settings.startPrepServings);
            random = settings.randomSeed == 0 ? new System.Random() : new System.Random(settings.randomSeed);
            ticketTimer = 0f;

            for (int i = 0; i < settings.initialTickets; i++) State.AddTicket(PickRecipe());

            State.Served += result => Notify($"SERVED #{result.OrderId}  GRADE {result.Grade}  +{result.Payout}");
        }

        private void Update()
        {
            ticketTimer += Time.deltaTime;
            if (ticketTimer < settings.ticketInterval) return;

            ticketTimer = 0f;
            State.AddTicket(PickRecipe());   // 대기 한도가 차 있으면 알아서 거절된다
        }

        private RecipeInfo PickRecipe()
        {
            var menu = settings.menu;
            if (menu == null || menu.Length == 0)
            {
                Debug.LogWarning("KitchenSettings.menu가 비어 있어 기본 6재료 레시피를 씁니다.", settings);
                return RecipeInfo.Fallback();
            }

            return RecipeInfo.From(menu[random.Next(menu.Length)]);
        }
    }
}
