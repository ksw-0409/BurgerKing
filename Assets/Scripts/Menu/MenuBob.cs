using UnityEngine;

namespace BurgerCoop.Menu
{
    // 메인 화면 로고와 장식이 위아래로 천천히 둥둥 뜨게 한다.
    public class MenuBob : MonoBehaviour
    {
        [SerializeField] private float amplitude = 12f;
        [SerializeField] private float period = 2.4f;
        [Tooltip("0~1. 여러 장식이 함께 움직이지 않게 시작 시점을 어긋나게 한다.")]
        [SerializeField, Range(0f, 1f)] private float phase;
        [Tooltip("도트 한 칸의 화면 크기(px). 이 단위로 끊어 움직여야 도트가 번지지 않는다.")]
        [SerializeField] private float pixelStep = 4f;

        private RectTransform rect;
        private Vector2 basePosition;

        private void Awake()
        {
            rect = (RectTransform)transform;
            basePosition = rect.anchoredPosition;
        }

        private void Update()
        {
            float wave = Mathf.Sin((Time.unscaledTime / period + phase) * Mathf.PI * 2f);
            float offset = Mathf.Round(wave * amplitude / pixelStep) * pixelStep;
            rect.anchoredPosition = basePosition + new Vector2(0f, offset);
        }
    }
}
