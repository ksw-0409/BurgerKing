using BurgerCoop.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.Kitchen
{
    // 범위 안에서 가장 가까운 장소를 찾고, Space로 상호작용한다.
    [RequireComponent(typeof(PlayerAvatar))]
    public class PlayerInteractor : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;

        private PlayerAvatar avatar;
        private InputAction interact;

        // HUD가 읽는 값
        public IInteractable Target { get; private set; }
        public bool TargetAvailable { get; private set; }
        public string TargetReason { get; private set; }

        private void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();
            interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/space");
            interact.performed += OnInteract;
        }

        private void OnEnable() => interact.Enable();
        private void OnDisable() => interact.Disable();

        private void OnDestroy()
        {
            interact.performed -= OnInteract;
            interact.Dispose();
        }

        private void Update()
        {
            // 미니게임 중이거나 막 끝난 직후에는 대상을 잡지 않는다 (Space가 겹치는 문제 방지)
            if (avatar.MovementLocked || Game.Session.IsBlocked)
            {
                Target = null;
                TargetAvailable = false;
                TargetReason = null;
                return;
            }

            float range = Game.Settings.interactRange;
            Station nearest = null;
            float best = float.MaxValue;
            Vector2 here = transform.position;
            foreach (var station in Station.All)
            {
                float d = Vector2.Distance(here, station.transform.position);
                if (d <= range && d < best)
                {
                    best = d;
                    nearest = station;
                }
            }

            Target = nearest;
            TargetAvailable = false;
            TargetReason = null;
            if (nearest != null)
            {
                TargetAvailable = nearest.CanInteract(avatar, out string reason);
                TargetReason = reason;
            }
        }

        private void OnInteract(InputAction.CallbackContext _)
        {
            if (Target == null || avatar.MovementLocked || Game.Session.IsBlocked) return;
            if (Game.Commands == null || Game.Commands.HasPendingRequest) return;   // 호스트 응답을 기다리는 중

            if (TargetAvailable) Target.Interact(avatar);
            else if (!string.IsNullOrEmpty(TargetReason)) Game.Notify(TargetReason);
        }
    }
}
