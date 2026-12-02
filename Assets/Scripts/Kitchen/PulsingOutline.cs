using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 타일 위에 깜빡이는 사각 테두리 하나. 목적지 테두리(DestinationOutline)와 창고 테두리(ItemStorage)가 같이 쓴다.
    public class PulsingOutline
    {
        private static readonly Vector2[] EdgeDirections = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        private static Sprite pixel;   // 모든 테두리가 같이 쓴다

        private readonly SpriteRenderer[] edges;
        private readonly Color color;

        public bool Visible { get; private set; }

        public PulsingOutline(Transform parent, Vector2 size, Vector2 offset, float thickness, Color color, int sortingOrder)
        {
            this.color = color;
            edges = CreateEdges(parent, size, offset, thickness, color, sortingOrder);
            SetVisible(false);
        }

        public void SetVisible(bool on)
        {
            Visible = on;
            foreach (var edge in edges) edge.enabled = on;
        }

        // 켜져 있을 때 매 프레임 불러 불투명도를 minAlpha와 1 사이로 오르내리게 한다
        public void Tick(float pulseSpeed, float minAlpha)
        {
            if (!Visible) return;

            float wave = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
            var c = color;
            c.a = Mathf.Lerp(minAlpha, 1f, wave) * color.a;
            foreach (var edge in edges) edge.color = c;
        }

        // 위, 아래, 왼쪽, 오른쪽 변을 1x1 흰 스프라이트를 늘려 만든다. 모서리가 비지 않게 가로 변을 두께만큼 길게 한다.
        private static SpriteRenderer[] CreateEdges(Transform parent, Vector2 size, Vector2 offset, float thickness, Color color, int sortingOrder)
        {
            var result = new SpriteRenderer[EdgeDirections.Length];
            for (int i = 0; i < EdgeDirections.Length; i++)
            {
                Vector2 dir = EdgeDirections[i];
                bool horizontal = dir.y != 0f;

                var go = new GameObject("Outline_" + i);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = offset + new Vector2(dir.x * (size.x - thickness), dir.y * (size.y - thickness)) * 0.5f;
                go.transform.localScale = horizontal
                    ? new Vector3(size.x, thickness, 1f)
                    : new Vector3(thickness, size.y - thickness * 2f, 1f);

                var view = go.AddComponent<SpriteRenderer>();
                view.sprite = Pixel();
                view.color = color;
                view.sortingOrder = sortingOrder;
                result[i] = view;
            }
            return result;
        }

        private static Sprite Pixel()
        {
            if (pixel != null) return pixel;

            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            pixel = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            return pixel;
        }
    }
}
