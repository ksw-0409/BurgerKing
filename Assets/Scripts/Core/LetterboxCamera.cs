using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Core
{
    // 화면 비율이 기준(16:9)과 달라도 기준 영역을 잘리지 않게 통째로 보여 주고, 남는 곳은 띠로 채운다.
    // 카메라는 높이 기준이라 16:10, 4:3 모니터에서 좌우가 잘리던 문제를 막는다. UI는 LetterboxCanvas가 같은 영역에 맞춘다.
    [RequireComponent(typeof(Camera))]
    public class LetterboxCamera : MonoBehaviour
    {
        // 모든 UI보다 위에 그려, 카메라가 그리지 않는 띠 영역과 기준 영역 밖으로 삐져나온 UI를 함께 가린다
        private const int BarSortingOrder = short.MaxValue;

        [Tooltip("이 비율의 영역을 화면 가운데에 그린다 (CanvasScaler 기준 해상도와 같게 둔다)")]
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [SerializeField] private Color barColor = Color.black;

        private Camera targetCamera;
        private GameObject barCanvas;
        private RectTransform firstBar;
        private RectTransform secondBar;
        private int appliedWidth;
        private int appliedHeight;

        private void Awake()
        {
            targetCamera = GetComponent<Camera>();
            CreateBars();
            Apply();
        }

        // 전체 화면 전환이나 창 크기 변경으로 해상도가 바뀌었을 때만 다시 계산한다
        private void LateUpdate()
        {
            if (Screen.width != appliedWidth || Screen.height != appliedHeight) Apply();
        }

        private void OnDestroy()
        {
            if (barCanvas != null) Destroy(barCanvas);
        }

        private void Apply()
        {
            appliedWidth = Screen.width;
            appliedHeight = Screen.height;
            if (appliedWidth <= 0 || appliedHeight <= 0) return;

            float targetAspect = referenceResolution.x / referenceResolution.y;
            float screenAspect = (float)appliedWidth / appliedHeight;
            Rect view;

            if (screenAspect > targetAspect)
            {
                // 화면이 더 넓다: 좌우에 띠
                float width = targetAspect / screenAspect;
                view = new Rect((1f - width) * 0.5f, 0f, width, 1f);
                SetBar(firstBar, new Vector2(0f, 0f), new Vector2(view.xMin, 1f));
                SetBar(secondBar, new Vector2(view.xMax, 0f), new Vector2(1f, 1f));
            }
            else
            {
                // 화면이 더 좁다(또는 같다): 위아래에 띠
                float height = screenAspect / targetAspect;
                view = new Rect(0f, (1f - height) * 0.5f, 1f, height);
                SetBar(firstBar, new Vector2(0f, 0f), new Vector2(1f, view.yMin));
                SetBar(secondBar, new Vector2(0f, view.yMax), new Vector2(1f, 1f));
            }

            targetCamera.rect = view;
        }

        private static void SetBar(RectTransform bar, Vector2 anchorMin, Vector2 anchorMax)
        {
            bar.anchorMin = anchorMin;
            bar.anchorMax = anchorMax;
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            // 띠 두께가 0이면 그리지 않는다 (기준 비율과 같은 화면)
            bar.gameObject.SetActive(anchorMax.x - anchorMin.x > 0f && anchorMax.y - anchorMin.y > 0f);
        }

        private void CreateBars()
        {
            barCanvas = new GameObject("LetterboxBars", typeof(RectTransform), typeof(Canvas));
            var canvas = barCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BarSortingOrder;

            firstBar = CreateBar("Bar0");
            secondBar = CreateBar("Bar1");
        }

        private RectTransform CreateBar(string barName)
        {
            var go = new GameObject(barName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(barCanvas.transform, false);
            var image = go.GetComponent<Image>();
            image.color = barColor;
            image.raycastTarget = false;   // 띠 위에서는 누를 UI가 없다
            return (RectTransform)go.transform;
        }
    }
}
