using System;
using BurgerCoop.Core;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 다른 플레이어에게 보여줘야 하는 값: 어디에서 무엇을 하고 있는지. 협동 때 이 스냅샷을 동기화한다.
    public readonly struct PlayerSnapshot
    {
        public readonly Vector2 Position;
        public readonly PlayerActivity Activity;

        public PlayerSnapshot(Vector2 position, PlayerActivity activity)
        {
            Position = position;
            Activity = activity;
        }
    }

    public class PlayerAvatar : MonoBehaviour
    {
        public PlayerActivity Activity { get; private set; }
        // 판이 끝나면 다른 곳(계산서, 미니게임)이 잠금을 풀어도 움직이거나 상호작용하지 못한다.
        public bool MovementLocked => movementLocked || (GameManager.Instance != null && GameManager.Instance.MatchOver);
        private bool movementLocked;
        public event Action<PlayerActivity> ActivityChanged;

        public void SetActivity(PlayerActivity activity)
        {
            if (Activity == activity) return;
            Activity = activity;
            ActivityChanged?.Invoke(activity);
        }

        // 손에 든 물건과 개수. 원본은 호스트의 주방 상태(KitchenState)이고, 여기 값은 NetworkGame이 맞추는 표시용 사본이다.
        // 접시만 여러 장을 든다.
        public CarryItem Held => HeldStack.Item;
        public int HeldCount => HeldStack.Count;
        public ItemStack HeldStack { get; private set; }
        public event Action<ItemStack> HeldChanged;
        // 든 물건이 거쳐 온 자리 (오래된 것부터). Esc로 내려놓을 때 되돌릴 곳이다. 내 캐릭터에서만 쓴다.
        public ItemSpot[] HeldTrail { get; private set; } = ItemTrail.Empty;

        public void SetHeld(CarryItem item, int count = 1) => SetHeld(new ItemStack(item, count));

        public void SetHeld(ItemStack stack, ItemSpot[] trail)
        {
            HeldTrail = stack.IsEmpty || trail == null ? ItemTrail.Empty : trail;
            SetHeld(stack);
        }

        public void SetHeld(ItemStack stack)
        {
            if (stack.IsEmpty) HeldTrail = ItemTrail.Empty;
            if (HeldStack.Item == stack.Item && HeldStack.Count == stack.Count) return;
            HeldStack = stack;
            HeldChanged?.Invoke(stack);
        }

        public void SetMovementLocked(bool locked) => movementLocked = locked;

        public PlayerSnapshot GetSnapshot() => new PlayerSnapshot(transform.position, Activity);
    }
}
