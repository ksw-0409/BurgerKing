using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 자리 위에 띄우는 물건 아이콘 하나. 그림 크기가 제각각이어도 같은 크기로 맞추고, 대상이 되면 부드럽게 키운다.
    // icons를 넘기고 거기에 외곽선 설정이 있으면 그림 둘레에 외곽선을 두른다.
    public class SpotIcon
    {
        private readonly SpriteRenderer view;
        private readonly float size;
        private float scale = 1f;       // 대상일 때 커지는 배율
        private float sizeScale = 1f;   // 물건별 크기 배율 (ItemIconSet.ScaleOf)
        private readonly SpriteRim rim;

        public SpotIcon(Transform parent, string name, Vector3 localPosition, float size, int sortingOrder,
                        ItemIconSet icons = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            view = go.AddComponent<SpriteRenderer>();
            view.sortingOrder = sortingOrder;
            this.size = size;
            if (icons != null && icons.HasRim) rim = new SpriteRim(view, icons);
            Show(null);
        }

        // null이면 숨긴다
        public void Show(Sprite sprite, float alpha = 1f, float sizeScale = 1f)
        {
            this.sizeScale = sizeScale;
            view.sprite = sprite;
            view.enabled = sprite != null;
            view.color = new Color(1f, 1f, 1f, alpha);
            ApplyScale();
            rim?.Sync();   // 숨길 때는 ApplyScale이 바로 돌아가므로 여기서도 맞춘다
        }

        // 매 프레임 부른다. 켜져 있으면 highlightScale배까지 커지고, 꺼지면 원래 크기로 돌아간다.
        public void Tick(bool highlighted, float highlightScale, float speed)
        {
            float target = highlighted ? highlightScale : 1f;
            if (Mathf.Approximately(scale, target)) return;

            scale = Mathf.MoveTowards(scale, target, speed * Time.deltaTime);
            ApplyScale();
        }

        private void ApplyScale()
        {
            if (view.sprite == null) return;
            Vector3 bounds = view.sprite.bounds.size;
            float largest = Mathf.Max(Mathf.Max(bounds.x, bounds.y), 0.0001f);
            view.transform.localScale = Vector3.one * (size * sizeScale * scale / largest);
            rim?.Sync();
        }
    }
}
