using BurgerCoop.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 서빙 계산서 한 장의 모양 (프리팹에 붙어 있다). 버거 이름 / 등급 / 가격만 간단히 보여준다.
    public class ReceiptView : MonoBehaviour
    {
        [SerializeField] private Text nameText;
        [SerializeField] private Text gradeText;
        [SerializeField] private Text payoutText;

        public RectTransform Rect => (RectTransform)transform;

        private void Awake()
        {
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 20);
            foreach (var t in GetComponentsInChildren<Text>(true)) t.font = font;
        }

        public void Fill(ServeResult r)
        {
            nameText.text = r.Name;
            gradeText.text = $"등급 {r.Grade}";
            payoutText.text = $"+{r.Payout}";
            LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);
        }
    }
}
