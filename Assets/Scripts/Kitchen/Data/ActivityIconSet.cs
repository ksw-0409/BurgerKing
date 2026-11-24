using System;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 미니게임 중 머리 위에 띄울 활동 아이콘 표. 한 그림(프레임 묶음)을 여러 활동이 함께 쓸 수 있다.
    // Tools/Kitchen/Setup Player Art 메뉴가 채운다.
    [CreateAssetMenu(menuName = "BurgerCoop/Kitchen/Activity Icon Set", fileName = "ActivityIconSet")]
    public class ActivityIconSet : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public PlayerActivity[] activities;
            public Sprite[] frames;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [Tooltip("아이콘 애니메이션 초당 프레임 수")]
        [SerializeField, Min(0.1f)] private float fps = 6f;

        public float Fps => fps;

        // 이 활동에 띄울 그림이 없으면 null
        public Sprite[] FramesOf(PlayerActivity activity)
        {
            foreach (var entry in entries)
            {
                if (entry.activities == null || entry.frames == null || entry.frames.Length == 0) continue;
                if (Array.IndexOf(entry.activities, activity) >= 0) return entry.frames;
            }
            return null;
        }

#if UNITY_EDITOR
        public void EditorAssign(Entry[] value) => entries = value;
#endif
    }
}
