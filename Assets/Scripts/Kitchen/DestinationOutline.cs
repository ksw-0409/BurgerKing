using System.Collections.Generic;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 들고 있는 물건을 가져갈 장소 타일에 깜빡이는 초록 테두리를 띄운다. 같은 오브젝트의 IItemDestination으로 판단한다.
    // 내 캐릭터 기준으로만 띄우므로 PlayerInteractor가 매 프레임 ShowFor를 부른다.
    public class DestinationOutline : MonoBehaviour
    {
        public static readonly List<DestinationOutline> All = new List<DestinationOutline>();

        private const int SortingOrder = 10;   // 조리대 타일(-20~-9) 위
        private static readonly Vector2[] EdgeDirections = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

        [Tooltip("테두리 사각형 크기 (월드 단위). 타일의 보이는 면에 맞춘다")]
        [SerializeField] private Vector2 size = Vector2.one;
        [Tooltip("오브젝트 위치에서 테두리 중심까지 (월드 단위)")]
        [SerializeField] private Vector2 offset;
        [SerializeField, Min(0.01f)] private float thickness = 0.08f;
        [SerializeField] private Color color = new Color(0.3f, 1f, 0.4f, 1f);
        [Tooltip("깜빡이는 속도 (초당 회전, 라디안)")]
        [SerializeField, Min(0f)] private float pulseSpeed = 6f;
        [Tooltip("깜빡일 때 가장 흐린 불투명도")]
        [SerializeField, Range(0f, 1f)] private float minAlpha = 0.35f;

        private static Sprite pixel;   // 모든 테두리가 같이 쓴다

        private IItemDestination destination;
        private SpriteRenderer[] edges;
        private bool visible;

        private void Awake()
        {
            destination = GetComponent<IItemDestination>();
            if (destination == null) Debug.LogWarning("[DestinationOutline] IItemDestination이 없어 테두리를 띄우지 않습니다.", this);
            CreateEdges();
            SetVisible(false);
        }

        private void OnEnable() => All.Add(this);

        private void OnDisable()
        {
            All.Remove(this);
            SetVisible(false);
        }

        private void Update()
        {
            if (!visible) return;

            float wave = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
            var c = color;
            c.a = Mathf.Lerp(minAlpha, 1f, wave) * color.a;
            foreach (var edge in edges) edge.color = c;
        }

        // 들고 있는 물건(held)의 목적지를 켜고 나머지를 끈다. 빈손이면 모두 끈다.
        // 목적지가 모두 가운데 벽 건너편이면 거쳐 갈 전달대 칸도 켠다. 벽 위치는 전달대들의 x 평균이다.
        public static void ShowFor(CarryItem held, Vector2 playerPosition)
        {
            bool anyMain = false;
            float wallX = 0f;
            int relayCount = 0;
            foreach (var outline in All)
            {
                if (outline.destination == null || !outline.destination.IsRelay) continue;
                wallX += outline.transform.position.x;
                relayCount++;
            }
            if (relayCount > 0) wallX /= relayCount;

            bool reachableOnMySide = false;
            foreach (var outline in All)
            {
                bool on = outline.IsMainDestinationFor(held);
                outline.SetVisible(on);
                if (on && SameSide(outline.transform.position.x, playerPosition.x, wallX)) reachableOnMySide = true;
                anyMain |= on;
            }

            bool showRelays = anyMain && !reachableOnMySide && relayCount > 0;
            foreach (var outline in All)
            {
                if (outline.destination == null || !outline.destination.IsRelay) continue;
                outline.SetVisible(showRelays && outline.destination.Accepts(held));
            }
        }

        private bool IsMainDestinationFor(CarryItem held) =>
            held != CarryItem.None && destination != null && !destination.IsRelay && destination.Accepts(held);

        private static bool SameSide(float a, float b, float wallX) => (a < wallX) == (b < wallX);

        private void SetVisible(bool on)
        {
            visible = on;
            if (edges == null) return;
            foreach (var edge in edges) edge.enabled = on;
        }

        // 위, 아래, 왼쪽, 오른쪽 변을 1x1 흰 스프라이트를 늘려 만든다. 모서리가 비지 않게 가로 변을 두께만큼 길게 한다.
        private void CreateEdges()
        {
            edges = new SpriteRenderer[EdgeDirections.Length];
            for (int i = 0; i < EdgeDirections.Length; i++)
            {
                Vector2 dir = EdgeDirections[i];
                bool horizontal = dir.y != 0f;

                var go = new GameObject("Outline_" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = offset + new Vector2(dir.x * (size.x - thickness), dir.y * (size.y - thickness)) * 0.5f;
                go.transform.localScale = horizontal
                    ? new Vector3(size.x, thickness, 1f)
                    : new Vector3(thickness, size.y - thickness * 2f, 1f);

                var view = go.AddComponent<SpriteRenderer>();
                view.sprite = Pixel();
                view.color = color;
                view.sortingOrder = SortingOrder;
                edges[i] = view;
            }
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
