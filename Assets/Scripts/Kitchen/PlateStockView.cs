using BurgerCoop.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 화면 아래에 쌓기대의 깨끗한 접시 수를 접시 아이콘으로 보여준다. 숫자 대신 접시를 옆으로 겹쳐 착착 쌓아 한눈에 보이게 한다.
    // 아이콘은 이 오브젝트의 자식으로 필요한 만큼 만들어 두고 껐다 켠다. 오른쪽 끝부터 왼쪽으로 늘어나고, 나중 접시가 앞에 그려진다.
    public class PlateStockView : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;

        [SerializeField] private Sprite plateSprite;
        [Tooltip("아이콘 한 변 크기 (픽셀)")]
        [SerializeField, Min(8f)] private float iconSize = 96f;
        [Tooltip("다음 접시가 옆으로 비켜나는 거리 (픽셀). 아이콘 크기보다 작으면 겹쳐 쌓인다")]
        [SerializeField, Min(1f)] private float step = 32f;
        [Tooltip("이보다 많으면 이 개수까지만 그린다")]
        [SerializeField, Min(1)] private int maxIcons = 16;

        private readonly List<Image> icons = new List<Image>();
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

        private void Refresh()
        {
            int count = Mathf.Min(Game.State.CleanPlates, maxIcons);
            while (icons.Count < count) icons.Add(CreateIcon(icons.Count));
            for (int i = 0; i < icons.Count; i++) icons[i].gameObject.SetActive(i < count);
        }

        private Image CreateIcon(int index)
        {
            var go = new GameObject("Plate_" + index, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);

            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);   // 오른쪽 아래 기준
            rect.pivot = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(iconSize, iconSize);
            rect.anchoredPosition = new Vector2(-index * step, 0f);

            var image = go.GetComponent<Image>();
            image.sprite = plateSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }
    }
}
