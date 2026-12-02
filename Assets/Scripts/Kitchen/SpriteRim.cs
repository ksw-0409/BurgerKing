using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 아이콘 그림 둘레에 단색 외곽선을 두른다. 같은 그림을 단색으로 칠한 사본 8장을 사방으로 조금씩 밀어 본체 뒤에 그린다.
    // 아이콘 스프라이트는 그림 부분만 감싸게 잘려 있어, 셰이더로 이웃 픽셀을 보는 방식은 가장자리가 잘리기 때문이다.
    public class SpriteRim
    {
        private static readonly Vector2[] Directions =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
            new Vector2(1f, 1f).normalized, new Vector2(1f, -1f).normalized,
            new Vector2(-1f, 1f).normalized, new Vector2(-1f, -1f).normalized,
        };

        // 같은 층에서 본체보다 뒤에 그려지게 한다 (직교 카메라는 z 거리로 정렬한다)
        private const float BehindZ = 0.01f;
        // 이보다 흐린 본체(쌓기대에 아직 없는 재료 등)에는 두르지 않는다. 사본이 겹친 곳이 진해지고 흐린 그림 너머로 비치기 때문이다
        private const float OpaqueAlpha = 0.999f;

        private readonly SpriteRenderer target;
        private readonly SpriteRenderer[] copies;
        private readonly Color color;
        private readonly float width;

        public SpriteRim(SpriteRenderer target, ItemIconSet style)
        {
            this.target = target;
            color = style.RimColor;
            width = style.RimWidth;

            copies = new SpriteRenderer[Directions.Length];
            for (int i = 0; i < copies.Length; i++)
            {
                var go = new GameObject("Rim_" + i);
                go.transform.SetParent(target.transform, false);
                var copy = go.AddComponent<SpriteRenderer>();
                copy.sharedMaterial = style.RimMaterial;
                copy.sortingOrder = target.sortingOrder;
                copies[i] = copy;
            }
            Sync();
        }

        public void Hide()
        {
            foreach (var copy in copies) copy.enabled = false;
        }

        // 본체의 그림, 크기, 알파가 바뀔 때마다 부른다. 반투명이면 외곽선을 숨긴다
        public void Sync()
        {
            bool on = target.enabled && target.sprite != null && target.color.a >= OpaqueAlpha;

            // 자식이라 본체 크기만큼 함께 커지므로, 그만큼 나눠 월드 두께를 일정하게 둔다
            float parentScale = Mathf.Max(Mathf.Abs(target.transform.lossyScale.x), 0.0001f);
            float offset = width / parentScale;
            float z = BehindZ / parentScale;

            for (int i = 0; i < copies.Length; i++)
            {
                var copy = copies[i];
                copy.enabled = on;
                if (!on) continue;
                copy.sprite = target.sprite;
                copy.color = color;
                copy.transform.localPosition = new Vector3(Directions[i].x * offset, Directions[i].y * offset, z);
            }
        }
    }
}
