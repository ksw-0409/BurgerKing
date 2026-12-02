using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 들고 있는 물건을 머리 위에 작은 아이콘으로 보여준다. 내 캐릭터와 상대 캐릭터 모두 같은 방식으로 쓴다.
    // 물건별 이미지는 ItemIconSet에서 가져온다. 그림이 없는 물건은 동그라미를 대신 그린다.
    [RequireComponent(typeof(PlayerAvatar))]
    public class HeldItemIcon : MonoBehaviour
    {
        private const int CirclePixels = 32;
        private const int SortingOrder = 21;   // 플레이어와 상대의 활동 글자(20)보다 위

        [SerializeField] private ItemIconSet icons;
        [Tooltip("그림이 없는 물건에 대신 그릴 동그라미 색")]
        [SerializeField] private Color fallbackColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        [Tooltip("캐릭터 중심에서 아이콘까지의 높이 (월드 단위)")]
        [SerializeField] private float height = 1.75f;
        [Tooltip("아이콘 크기 (월드 단위)")]
        [SerializeField, Min(0.05f)] private float size = 0.6f;
        [Tooltip("접시를 여러 장 들었을 때 최대 몇 장까지 겹쳐 그릴지")]
        [SerializeField, Min(1)] private int maxStacked = 5;
        [Tooltip("겹쳐 그릴 때 한 장마다 올라가는 높이 (월드 단위)")]
        [SerializeField, Min(0f)] private float stackStep = 0.1f;

        private static Sprite circle;   // 모든 캐릭터가 같이 쓴다

        private PlayerAvatar avatar;
        private SpriteRenderer[] layers;   // 0번이 맨 아래 장
        private SpriteRim[] rims;          // 층마다 하나. 외곽선 설정이 없으면 null

        private void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();

            layers = new SpriteRenderer[Mathf.Max(maxStacked, 1)];
            bool withRim = icons != null && icons.HasRim;
            rims = new SpriteRim[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                var go = new GameObject("HeldItemIcon_" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * (height + stackStep * i);
                layers[i] = go.AddComponent<SpriteRenderer>();
                layers[i].sortingOrder = SortingOrder + i;   // 위에 쌓인 장이 앞에 보인다
                if (withRim) rims[i] = new SpriteRim(layers[i], icons);
            }

            avatar.HeldChanged += Show;
            Show(avatar.HeldStack);
        }

        private void OnDestroy()
        {
            if (avatar != null) avatar.HeldChanged -= Show;
        }

        // 든 개수만큼 겹쳐 그린다 (접시만 2장 이상이 된다)
        private void Show(ItemStack held)
        {
            int visible = held.IsEmpty ? 0 : Mathf.Clamp(held.Count, 1, layers.Length);
            Sprite found = held.IsEmpty || icons == null ? null : icons.HeldSpriteOf(held.Item);
            Sprite sprite = found != null ? found : Circle();

            // 스프라이트 크기가 제각각이어도 화면에서는 같은 크기로 보이게 맞춘다
            float largest = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            float itemScale = found != null ? icons.ScaleOf(held.Item) : 1f;
            Vector3 scale = Vector3.one * (size * itemScale / Mathf.Max(largest, 0.0001f));

            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                // 대신 그리는 동그라미에는 외곽선을 두르지 않는다
                layer.enabled = i < visible;
                if (layer.enabled)
                {
                    layer.sprite = sprite;
                    layer.color = found != null ? Color.white : fallbackColor;
                    layer.transform.localScale = scale;
                }
                if (rims[i] == null) continue;
                if (found != null) rims[i].Sync();
                else rims[i].Hide();
            }
        }

        // 임시 아이콘용 흰 동그라미. 색은 SpriteRenderer.color로 입힌다.
        private static Sprite Circle()
        {
            if (circle != null) return circle;

            var texture = new Texture2D(CirclePixels, CirclePixels, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,   // 픽셀 아트와 어울리게 번지지 않게 한다
                wrapMode = TextureWrapMode.Clamp,
            };
            float radius = CirclePixels * 0.5f;
            for (int y = 0; y < CirclePixels; y++)
            {
                for (int x = 0; x < CirclePixels; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    bool inside = dx * dx + dy * dy <= radius * radius;
                    texture.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            texture.Apply();

            circle = Sprite.Create(texture, new Rect(0, 0, CirclePixels, CirclePixels), new Vector2(0.5f, 0.5f), CirclePixels);
            return circle;
        }
    }
}
