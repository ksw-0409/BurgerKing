using BurgerCoop.Core;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 상태를 화면에 보여주기만 한다. TMP/한글 폰트가 아직 없어서 영문 짧은 라벨과 숫자로 표시한다.
    public class KitchenHud : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;
        [SerializeField] private PlayerInteractor interactor;

        [Header("텍스트")]
        [SerializeField] private Text moneyText;
        [SerializeField] private Text platesText;
        [SerializeField] private Text ticketsText;
        [SerializeField] private Text ordersText;
        [SerializeField] private Text promptText;
        [SerializeField] private Text messageText;
        [SerializeField] private Text hintText;

        [Header("색")]
        [SerializeField] private Color promptReadyColor = Color.white;
        [SerializeField] private Color promptBlockedColor = new Color(1f, 0.55f, 0.45f, 1f);
        [SerializeField, Min(0.5f)] private float messageSeconds = 2.5f;

        private float messageUntil;
        private readonly StringBuilder builder = new StringBuilder();

        private void Start()
        {
            Game.State.Changed += Refresh;
            Game.Message += ShowMessage;
            messageText.text = "";
            Refresh();
        }

        private void OnDestroy()
        {
            if (Game != null && Game.State != null) Game.State.Changed -= Refresh;
            if (Game != null) Game.Message -= ShowMessage;
        }

        private void Update()
        {
            UpdatePrompt();

            if (messageUntil > 0f && Time.unscaledTime >= messageUntil)
            {
                messageUntil = 0f;
                messageText.text = "";
            }
        }

        private void ShowMessage(string text)
        {
            messageText.text = text;
            messageUntil = Time.unscaledTime + messageSeconds;
        }

        private void UpdatePrompt()
        {
            if (Game.Session.CanLeave)
            {
                promptText.text = "";
                hintText.text = "[ESC] LEAVE  (PROGRESS IS KEPT)";
                return;
            }

            hintText.text = Game.Session.IsPlaying ? "" : "WASD MOVE   E PICK UP / PLACE   SPACE INTERACT   ESC PUT BACK";

            // 쌓기대처럼 장소와 E 자리가 겹치면 두 안내를 나란히 띄운다
            var spot = interactor.SpotTarget;
            string spotPrompt = spot == null ? "" : spot.PromptFor(interactor.Avatar);
            string spotPart = string.IsNullOrEmpty(spotPrompt) ? "" : $"[E] {spotPrompt}";

            var target = interactor.Target;
            if (target == null)
            {
                promptText.text = spotPart;
                promptText.color = promptReadyColor;
                return;
            }

            string stationPart = interactor.TargetAvailable
                ? $"[SPACE] {target.Label}"
                : $"{target.Label}: {interactor.TargetReason}";
            promptText.text = spotPart.Length == 0 ? stationPart : $"{spotPart}     {stationPart}";
            promptText.color = interactor.TargetAvailable || spotPart.Length > 0 ? promptReadyColor : promptBlockedColor;
        }

        private void Refresh()
        {
            var s = Game.State;
            moneyText.text = $"MONEY  {s.Money}";
            platesText.text = "";   // 깨끗한 접시는 PlateStockView가 아이콘으로, 더러운 접시는 반환구에 쌓아 보여준다
            ticketsText.text = $"ORDERS  {s.Orders.Count}/{s.MaxActiveOrders}";

            builder.Clear();
            foreach (var order in s.Orders)
            {
                builder.Append('#').Append(order.Id).Append("   ");
                AppendStep(order, OrderStep.Bun, "BUN");
                AppendStep(order, OrderStep.Patty, "PATTY");
                AppendStep(order, OrderStep.Stack, "STACK");
                if (order.ReadyToServe) builder.Append("READY");
                builder.Append('\n');
            }
            ordersText.text = builder.Length == 0 ? "NO ORDERS" : builder.ToString();
        }

        // 별 수 = 끝남, ... = 누가 하는 중, - = 아직
        private void AppendStep(Order order, OrderStep step, string name)
        {
            builder.Append(name).Append(' ');
            if (order.IsDone(step)) builder.Append(order.StarsOf(step));
            else if (order.IsClaimed(step)) builder.Append("...");
            else builder.Append('-');
            builder.Append("   ");
        }
    }
}
