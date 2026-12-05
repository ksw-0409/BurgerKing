using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Core
{
    // Screen Space Overlay 캔버스의 UI를 기준 해상도(16:9) 영역 안에 가둔다. LetterboxCamera가 그리는 영역과 겹친다.
    // 캔버스는 항상 화면 전체를 덮으므로, 기준 해상도 크기의 컨테이너를 가운데 두고 기존 자식을 그 아래로 옮긴다.
    // 가장자리에 붙인 HUD가 띠 위가 아니라 기준 영역의 가장자리에 붙게 된다.
    // 다른 UI 스크립트가 Awake/Start에서 크기를 읽기 전에 옮기려고 먼저 실행한다.
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(Canvas))]
    public class LetterboxCanvas : MonoBehaviour
    {
        private const string ContainerName = "Letterbox";

        private void Awake()
        {
            Vector2 size = ConfigureScaler();
            RectTransform container = CreateContainer(size);
            MoveChildrenInto(container);
        }

        // 기준 해상도가 화면 안에 다 들어가도록 넓히는 쪽(Expand)으로 맞춘다. 남는 쪽은 띠가 된다.
        private Vector2 ConfigureScaler()
        {
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) return new Vector2(1920f, 1080f);

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return scaler.referenceResolution;
        }

        private RectTransform CreateContainer(Vector2 size)
        {
            var go = new GameObject(ContainerName, typeof(RectTransform));
            var container = (RectTransform)go.transform;
            container.SetParent(transform, false);
            container.anchorMin = container.anchorMax = container.pivot = new Vector2(0.5f, 0.5f);
            container.sizeDelta = size;
            container.anchoredPosition = Vector2.zero;
            return container;
        }

        // 그리는 순서가 바뀌지 않게 원래 순서대로 옮긴다. 컨테이너가 기준 해상도와 같은 크기라 앵커와 오프셋은 그대로 맞는다.
        private void MoveChildrenInto(RectTransform container)
        {
            var children = new List<Transform>();
            foreach (Transform child in transform)
                if (child != container) children.Add(child);

            foreach (Transform child in children) child.SetParent(container, false);
        }
    }
}
