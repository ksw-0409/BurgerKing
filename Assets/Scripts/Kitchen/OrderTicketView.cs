using System.Collections.Generic;
using BurgerCoop.MiniGames;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 주문서 한 장의 모양 (프리팹에 붙어 있다). 주문 내용을 받아 글자와 재료 줄을 채우기만 한다.
    public class OrderTicketView : MonoBehaviour
    {
        [SerializeField] private Text titleText;
        [SerializeField] private Text priceText;
        [SerializeField] private RectTransform rowsRoot;
        [Tooltip("재료 한 줄 템플릿 (비활성). 안에 Chip(Image)과 Name(Text)이 있다")]
        [SerializeField] private GameObject rowTemplate;

        public RectTransform Rect => (RectTransform)transform;
        public CanvasGroup Group => GetComponent<CanvasGroup>();

        // 주문서 위쪽 가장자리부터 제목 아래쪽까지의 높이 (배율 적용 전 로컬 단위). Fill 뒤에 읽는다.
        // 제목이 두 줄로 줄바꿈되어도 맞도록 실제 배치 결과로 잰다. 배율이 0이면 잴 수 없으므로 보이는 상태에서 읽어야 한다.
        public float HeaderHeight
        {
            get
            {
                var corners = new Vector3[4];
                titleText.rectTransform.GetWorldCorners(corners);
                float titleBottom = Rect.InverseTransformPoint(corners[0]).y;
                return Rect.rect.yMax - titleBottom;
            }
        }

        private void Awake()
        {
            // 한글이 나오는 OS 폰트를 쓴다 (폰트 에셋이 생기면 프리팹의 Text 폰트를 직접 지정해도 된다)
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 20);
            foreach (var t in GetComponentsInChildren<Text>(true)) t.font = font;
            rowTemplate.SetActive(false);
            FixTitleToTwoLines();
        }

        // 제목 길이에 따라 한 줄, 두 줄로 바뀌면 주문서마다 제목 칸 높이가 달라진다.
        // 항상 두 줄 높이를 차지하게 고정해 하단 줄에서 모든 주문서가 같은 모양으로 보이게 한다. 폰트가 정해진 뒤에 잰다.
        private void FixTitleToTwoLines()
        {
            var element = titleText.GetComponent<LayoutElement>();
            if (element == null) element = titleText.gameObject.AddComponent<LayoutElement>();

            string keep = titleText.text;
            titleText.text = "가\n가";
            element.minHeight = titleText.preferredHeight;
            titleText.text = keep;
        }

        public void Fill(Order order)
        {
            var info = order.Info;
            titleText.text = $"{info.Name} ({PattyDonenessInfo.NameOf(info.Doneness)})  #{order.Id}";
            priceText.text = $"D {info.PriceOf(BurgerGrade.D)}   C {info.PriceOf(BurgerGrade.C)}   B {info.PriceOf(BurgerGrade.B)}   " +
                             $"A {info.PriceOf(BurgerGrade.A)}   S {info.PriceOf(BurgerGrade.S)}";

            for (int i = rowsRoot.childCount - 1; i >= 0; i--)
            {
                var child = rowsRoot.GetChild(i).gameObject;
                if (child != rowTemplate) Destroy(child);
            }

            // 맨 위 재료부터 아래로 (쌓는 순서의 거꾸로 = 완성된 버거를 옆에서 본 모습). 맨 위는 항상 윗빵.
            AddRow(IngredientType.TopBun);
            IReadOnlyList<IngredientType> list = info.Ingredients;
            for (int i = list.Count - 1; i >= 0; i--) AddRow(list[i]);

            LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);
        }

        private void AddRow(IngredientType type)
        {
            var row = Instantiate(rowTemplate, rowsRoot);
            row.SetActive(true);
            row.transform.Find("Chip").GetComponent<Image>().color = IngredientVisuals.ColorOf(type);
            row.transform.Find("Name").GetComponent<Text>().text = IngredientVisuals.NameOf(type);
        }
    }
}
