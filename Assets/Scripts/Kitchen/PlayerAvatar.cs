using System;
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
        public bool MovementLocked { get; private set; }
        public event Action<PlayerActivity> ActivityChanged;

        public void SetActivity(PlayerActivity activity)
        {
            if (Activity == activity) return;
            Activity = activity;
            ActivityChanged?.Invoke(activity);
        }

        public void SetMovementLocked(bool locked) => MovementLocked = locked;

        public PlayerSnapshot GetSnapshot() => new PlayerSnapshot(transform.position, Activity);
    }
}
