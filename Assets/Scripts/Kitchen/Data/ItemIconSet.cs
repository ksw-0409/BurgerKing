using System;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 물건별 아이콘 표. 머리 위 아이콘, 전달대, 쌓기대가 같은 그림을 쓰도록 한곳에 둔다.
    [CreateAssetMenu(menuName = "BurgerCoop/Kitchen/Item Icon Set", fileName = "ItemIconSet")]
    public class ItemIconSet : ScriptableObject
    {
        [Serializable]
        private struct Entry
        {
            public CarryItem item;
            public Sprite sprite;
        }

        [Tooltip("Assets/Art/Icons의 물건 그림")]
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        // 그림이 없으면 null
        public Sprite SpriteOf(CarryItem item)
        {
            foreach (var entry in entries)
                if (entry.item == item) return entry.sprite;
            return null;
        }
    }
}
