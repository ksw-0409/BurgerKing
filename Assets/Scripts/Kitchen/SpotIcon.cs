using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 자리 위에 띄우는 물건 아이콘 하나. 그림 크기가 제각각이어도 같은 크기로 맞추고, 대상이 되면 부드럽게 키운다.
    public class SpotIcon
    {
        private readonly SpriteRenderer view;
        private readonly float size;
        private float scale = 1f;

        public SpotIcon(Transform parent, string name, Vector3 localPosition, float size, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            view = go.AddComponent<SpriteRenderer>();
            view.sortingOrder = sortingOrder;
            this.size = size;
            Show(null);
        }

        // null이면 숨긴다
        public void Show(Sprite sprite, float alpha = 1f)
        {
            view.sprite = sprite;
            view.enabled = sprite != null;
            view.color = new Color(1f, 1f, 1f, alpha);
            ApplyScale();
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
            view.transform.localScale = Vector3.one * (size * scale / largest);
        }
    }
}
