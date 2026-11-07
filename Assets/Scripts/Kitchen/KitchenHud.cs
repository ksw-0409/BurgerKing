using BurgerCoop.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 골드(번 돈)를 화면에 보여준다. 주문서는 OrderTicketView/SideOrderPanel이, 깨끗한 접시는 PlateStockView가 맡는다.
    // 개발 중 쓰던 영어 안내(조작법, E/SPACE 프롬프트, 알림, 주문 진행 목록)는 지웠다.
    public class KitchenHud : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;

        [SerializeField] private Text moneyText;

        private KitchenState subscribed;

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

        private void Refresh() => moneyText.text = $"MONEY  {Game.State.Money}";
    }
}
