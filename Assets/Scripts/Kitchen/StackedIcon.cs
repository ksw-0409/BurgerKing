using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 같은 물건 아이콘을 개수만큼 조금씩 위로 겹쳐 그린다 (접시 더미). 1개면 SpotIcon 하나와 같다.
    // 너무 높게 쌓이지 않도록 maxVisible장까지만 그린다.
    public class StackedIcon
    {
        private readonly SpotIcon[] layers;

        public StackedIcon(Transform parent, string name, Vector3 localPosition, float size, int sortingOrder,
                           int maxVisible = 5, float step = 0.08f, ItemIconSet icons = null)
        {
            layers = new SpotIcon[Mathf.Max(maxVisible, 1)];
            for (int i = 0; i < layers.Length; i++)
            {
                // 위에 쌓인 장이 앞에 보이도록 그리는 순서를 하나씩 올린다
                var position = localPosition + Vector3.up * (step * i);
                layers[i] = new SpotIcon(parent, $"{name}_{i}", position, size, sortingOrder + i, icons);
            }
        }

        // sprite가 null이거나 count가 0이면 숨긴다
        public void Show(Sprite sprite, int count, float alpha = 1f, float sizeScale = 1f)
        {
            int visible = sprite == null ? 0 : Mathf.Clamp(count, 0, layers.Length);
            for (int i = 0; i < layers.Length; i++) layers[i].Show(i < visible ? sprite : null, alpha, sizeScale);
        }

        public void Tick(bool highlighted, float highlightScale, float speed)
        {
            foreach (var layer in layers) layer.Tick(highlighted, highlightScale, speed);
        }
    }
}
