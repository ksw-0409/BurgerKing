using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 미니게임 중인 플레이어 머리 위에 하고 있는 일을 움직이는 아이콘으로 띄운다.
    // 활동은 위치와 함께 동기화되므로 상대 화면에서도 보인다. 내 화면에서는 미니게임 창이 가린다.
    [RequireComponent(typeof(PlayerAvatar))]
    public class PlayerActivityIcon : MonoBehaviour
    {
        private const int SortingOrder = 26;   // 들고 있는 물건 아이콘(21~25)보다 앞, 키 안내(30)보다 뒤

        [SerializeField] private ActivityIconSet icons;
        [Tooltip("빈손일 때 캐릭터 중심에서 아이콘까지의 높이 (월드 단위)")]
        [SerializeField] private float height = 1.85f;
        [Tooltip("물건을 들었을 때 들고 있는 아이콘 위로 더 올릴 높이 (월드 단위)")]
        [SerializeField] private float heldExtraHeight = 0.6f;
        [Tooltip("접시를 겹쳐 들 때 한 장마다 더 올릴 높이. HeldItemIcon의 stackStep과 맞춘다")]
        [SerializeField, Min(0f)] private float heldStackStep = 0.1f;
        [Tooltip("아이콘 크기 (월드 단위). 들고 있는 물건 아이콘보다 조금 크게 둔다")]
        [SerializeField, Min(0.05f)] private float size = 0.8f;

        private PlayerAvatar avatar;
        private SpriteRenderer view;
        private Sprite[] frames;
        private float playTime;

        private void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();

            var go = new GameObject("ActivityIcon");
            go.transform.SetParent(transform, false);
            view = go.AddComponent<SpriteRenderer>();
            view.sortingOrder = SortingOrder;

            avatar.ActivityChanged += Show;
            Show(avatar.Activity);
        }

        private void OnDestroy()
        {
            if (avatar != null) avatar.ActivityChanged -= Show;
        }

        private void Show(PlayerActivity activity)
        {
            frames = icons != null ? icons.FramesOf(activity) : null;
            view.enabled = frames != null;
            playTime = 0f;
            if (!view.enabled) return;

            // 그림 크기가 달라도 화면에서는 같은 크기로 보이게 맞춘다
            Sprite first = frames[0];
            float largest = Mathf.Max(first.bounds.size.x, first.bounds.size.y);
            view.transform.localScale = Vector3.one * (size / Mathf.Max(largest, 0.0001f));
            view.sprite = first;
        }

        private void Update()
        {
            if (frames == null) return;

            playTime += Time.deltaTime;
            view.sprite = frames[Mathf.FloorToInt(playTime * icons.Fps) % frames.Length];
            view.transform.localPosition = Vector3.up * CurrentHeight();
        }

        // 물건을 들고 있으면 그 아이콘과 겹치지 않게 위로 올린다
        private float CurrentHeight()
        {
            var held = avatar.HeldStack;
            if (held.IsEmpty) return height;
            return height + heldExtraHeight + heldStackStep * Mathf.Max(held.Count - 1, 0);
        }
    }
}
