using BurgerCoop.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 골드(번 돈, 왼쪽 아래)와 남은 시간(위 가운데)을 화면에 보여준다. 주문서는 OrderTicketView/SideOrderPanel이, 깨끗한 접시는 PlateStockView가 맡는다.
    // 개발 중 쓰던 영어 안내(조작법, E/SPACE 프롬프트, 알림, 주문 진행 목록)는 지웠다.
    public class KitchenHud : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;

        [Tooltip("숫자만 쓴다. 옆의 동전 아이콘이 골드임을 알려 준다")]
        [SerializeField] private Text moneyText;
        [Tooltip("돈이 늘면 글자가 이 배율까지 커졌다가 돌아온다")]
        [SerializeField, Min(1f)] private float gainPulseScale = 1.25f;
        [SerializeField, Min(0.01f)] private float gainPulseSeconds = 0.25f;
        [SerializeField] private Text timerText;
        [Tooltip("남은 시간이 이 초 이하면 시간 글자가 경고색이 된다")]
        [SerializeField, Min(0f)] private float warnSeconds = 10f;
        [SerializeField] private Color timerColor = Color.white;
        [SerializeField] private Color warnColor = new Color(1f, 0.3f, 0.25f);
        [Tooltip("경고 구간에서 초가 바뀔 때마다 시간 글자가 이 배율까지 커졌다가 돌아온다")]
        [SerializeField, Min(1f)] private float warnPulseScale = 1.3f;
        [SerializeField, Min(0.01f)] private float warnPulseSeconds = 0.3f;

        private KitchenState subscribed;
        private int shownSeconds = -1;
        private int shownMoney = -1;
        private float pulseLeft;        // 골드 글자의 남은 강조 시간
        private float timerPulseLeft;   // 시간 글자의 남은 강조 시간

        private void Start()
        {
            subscribed = Game.State;
            subscribed.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (subscribed != null) subscribed.Changed -= Refresh;
        }

        private void Refresh()
        {
            int money = Game.State.Money;
            if (money == shownMoney) return;

            // 처음 그릴 때는 강조하지 않는다
            if (shownMoney >= 0 && money > shownMoney) pulseLeft = gainPulseSeconds;
            shownMoney = money;
            moneyText.text = money.ToString("N0");
        }

        private void Update()
        {
            Pulse(moneyText, ref pulseLeft, gainPulseSeconds, gainPulseScale);
            UpdateTimer();
            if (timerText != null) Pulse(timerText, ref timerPulseLeft, warnPulseSeconds, warnPulseScale);
        }

        // 남은 강조 시간만큼 커졌다가 원래 크기로 줄어든다
        private static void Pulse(Text text, ref float left, float duration, float scale)
        {
            if (left <= 0f) return;

            left = Mathf.Max(0f, left - Time.unscaledDeltaTime);
            text.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, scale, left / duration);
        }

        // 초가 바뀔 때만 글자를 다시 만든다. 남은 시간을 올림해 0:00은 정말 끝났을 때만 보인다.
        private void UpdateTimer()
        {
            if (timerText == null) return;

            float left = Game.MatchRunning || Game.MatchOver ? Game.TimeLeft : Game.Settings.matchDurationSeconds;
            int seconds = Mathf.CeilToInt(left);
            if (seconds == shownSeconds) return;

            shownSeconds = seconds;
            timerText.text = $"{seconds / 60}:{seconds % 60:00}";
            bool warn = seconds <= warnSeconds;
            timerText.color = warn ? warnColor : timerColor;
            // 마지막 몇 초는 초마다 두근거려 끝이 다가옴을 알린다. 0:00에서는 멈춘다
            if (warn && seconds > 0) timerPulseLeft = warnPulseSeconds;
        }
    }
}
