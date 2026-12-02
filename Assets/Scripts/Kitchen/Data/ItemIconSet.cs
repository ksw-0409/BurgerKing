using System;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 물건별 아이콘 표. 머리 위 아이콘, 전달대, 쌓기대가 같은 그림을 쓰도록 한곳에 둔다.
    // 놓인 물건은 위에서 본 그림, 들고 있는 물건은 옆에서 본 그림을 쓴다.
    [CreateAssetMenu(menuName = "BurgerCoop/Kitchen/Item Icon Set", fileName = "ItemIconSet")]
    public class ItemIconSet : ScriptableObject
    {
        [Serializable]
        private struct Entry
        {
            public CarryItem item;
            [Tooltip("선반, 전달대, 쌓기대에 놓인 모습 (탑다운)")]
            public Sprite sprite;
            [Tooltip("캐릭터가 들고 있을 때 머리 위 모습 (사이드뷰). 비우면 놓인 모습을 쓴다")]
            public Sprite heldSprite;
            [Tooltip("아이콘 크기 배율. 들고 있을 때와 놓인 자리 모두에 적용한다. 0이면 1로 본다")]
            [Min(0f)] public float scale;
        }

        [Tooltip("Assets/Art/Icons의 물건 그림")]
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        [Header("외곽선")]
        [Tooltip("그림 모양대로 단색으로 칠하는 머티리얼 (Assets/Art/Materials/IconRim). 비우면 외곽선을 그리지 않는다")]
        [SerializeField] private Material rimMaterial;
        [SerializeField] private Color rimColor = new Color(1f, 0.9f, 0.2f, 1f);
        [Tooltip("외곽선 두께 (월드 단위). 그림 크기와 상관없이 같은 두께로 보인다")]
        [SerializeField, Min(0f)] private float rimWidth = 0.03f;

        public Material RimMaterial => rimMaterial;
        public Color RimColor => rimColor;
        public float RimWidth => rimWidth;
        public bool HasRim => rimMaterial != null && rimWidth > 0f;

        // 놓인 모습. 그림이 없으면 null
        public Sprite SpriteOf(CarryItem item)
        {
            foreach (var entry in entries)
                if (entry.item == item) return entry.sprite;
            return null;
        }

        // 들고 있는 모습. 사이드뷰가 없는 물건은 놓인 모습으로 대신한다
        public Sprite HeldSpriteOf(CarryItem item)
        {
            foreach (var entry in entries)
                if (entry.item == item) return entry.heldSprite != null ? entry.heldSprite : entry.sprite;
            return null;
        }

        // 아이콘은 그림 크기와 상관없이 같은 크기로 맞춰지므로, 더 크게 보일 물건은 배율로 키운다.
        // 배율 필드가 생기기 전 항목은 0으로 저장되어 있어 1로 본다
        public float ScaleOf(CarryItem item)
        {
            foreach (var entry in entries)
                if (entry.item == item) return entry.scale > 0f ? entry.scale : 1f;
            return 1f;
        }
    }
}
