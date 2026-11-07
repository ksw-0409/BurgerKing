using BurgerCoop.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.Kitchen
{
    // 범위 안에서 가장 가까운 장소를 찾아 Space로 상호작용하고, 가장 가까운 자리(창고, 전달대, 쌓기대)에서 E로 물건을 집거나 놓는다.
    [RequireComponent(typeof(PlayerAvatar))]
    public class PlayerInteractor : MonoBehaviour
    {
        private static GameManager Game => GameManager.Instance;

        private PlayerAvatar avatar;
        private InputAction interact;
        private InputAction pickUp;
        private InputAction putBack;

        // HUD가 읽는 값
        public IInteractable Target { get; private set; }
        public bool TargetAvailable { get; private set; }
        public string TargetReason { get; private set; }
        public IItemSpot SpotTarget { get; private set; }
        public PlayerAvatar Avatar => avatar;

        private void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();
            interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/space");
            interact.performed += OnInteract;
            pickUp = new InputAction("PickUp", InputActionType.Button, "<Keyboard>/e");
            pickUp.performed += OnPickUp;
            putBack = new InputAction("PutBack", InputActionType.Button, "<Keyboard>/escape");
            putBack.performed += OnPutBack;
        }

        private void OnEnable()
        {
            interact.Enable();
            pickUp.Enable();
            putBack.Enable();
        }

        private void OnDisable()
        {
            interact.Disable();
            pickUp.Disable();
            putBack.Disable();
            SetSpotTarget(null);   // 꺼진 채로 아이콘이 커져 있지 않게 한다
            DestinationOutline.ShowFor(CarryItem.None, transform.position);
        }

        private void OnDestroy()
        {
            interact.performed -= OnInteract;
            interact.Dispose();
            pickUp.performed -= OnPickUp;
            pickUp.Dispose();
            putBack.performed -= OnPutBack;
            putBack.Dispose();
        }

        private void Update()
        {
            // 미니게임 중이거나 막 끝난 직후에는 대상을 잡지 않는다 (Space가 겹치는 문제 방지)
            if (avatar.MovementLocked || Game.Session.IsBlocked)
            {
                Target = null;
                TargetAvailable = false;
                TargetReason = null;
                SetSpotTarget(null);
                DestinationOutline.ShowFor(CarryItem.None, transform.position);
                return;
            }

            float range = Game.Settings.interactRange;
            Vector2 here = transform.position;
            Station nearest = Nearest(Station.All, here, range);
            SetSpotTarget(NearestSpot(here, range));
            DestinationOutline.ShowFor(avatar.Held, here);   // 들고 있는 물건을 가져갈 곳에 초록 테두리

            Target = nearest;
            TargetAvailable = false;
            TargetReason = null;
            if (nearest != null)
            {
                TargetAvailable = nearest.CanInteract(avatar, out string reason);
                TargetReason = reason;
            }
        }

        // 쓸 수 있으면 대상 자리의 아이콘을 키운다. 창고는 같은 물건을 꺼내는 창고도 함께 키운다(야채 창고 두 칸).
        // 나머지는 원래 크기로 돌린다. 자리가 몇 개 안 되어 매 프레임 전부 훑는다.
        private void SetSpotTarget(IItemSpot spot)
        {
            SpotTarget = spot;
            bool usable = spot != null && spot.CanUse(avatar);
            var storage = spot as ItemStorage;
            foreach (var each in ItemSpots.All)
            {
                bool sameStorage = storage != null && each is ItemStorage other && other.Item == storage.Item;
                each.SetHighlighted(usable && (each == spot || sameStorage));
            }
        }

        // 범위 안에서 지금 쓸 수 있는 자리를 먼저 고른다. 쌓기 조리대처럼 쌓기대와 결과물 칸이 한 곳에 겹치기 때문이다.
        // 쓸 수 있는 자리가 없으면 가장 가까운 자리를 골라 이유를 안내한다.
        private IItemSpot NearestSpot(Vector2 here, float range)
        {
            IItemSpot nearestUsable = null, nearest = null;
            float bestUsable = float.MaxValue, best = float.MaxValue;
            foreach (var spot in ItemSpots.All)
            {
                float d = Vector2.Distance(here, spot.transform.position);
                if (d > range) continue;
                if (d < best)
                {
                    best = d;
                    nearest = spot;
                }
                if (d < bestUsable && spot.CanUse(avatar))
                {
                    bestUsable = d;
                    nearestUsable = spot;
                }
            }
            return nearestUsable ?? nearest;
        }

        private static T Nearest<T>(System.Collections.Generic.List<T> candidates, Vector2 here, float range) where T : Component
        {
            T nearest = null;
            float best = float.MaxValue;
            foreach (var candidate in candidates)
            {
                float d = Vector2.Distance(here, candidate.transform.position);
                if (d <= range && d < best)
                {
                    best = d;
                    nearest = candidate;
                }
            }
            return nearest;
        }

        // 창고는 내 손만 바꾸어 바로 처리하고, 공용 자리는 호스트에 묻는다. 응답을 기다리는 동안은 받지 않는다.
        private void OnPickUp(InputAction.CallbackContext _)
        {
            if (SpotTarget == null || avatar.MovementLocked || Game.Session.IsBlocked) return;
            if (Game.Commands == null || Game.Commands.HasPendingRequest) return;
            SpotTarget.Use(avatar);
        }

        // 미니게임 중의 Esc는 나가기라서, 걸어 다닐 때만 내려놓기로 받는다
        private void OnPutBack(InputAction.CallbackContext _)
        {
            if (avatar.MovementLocked || Game.Session.IsBlocked) return;
            ItemSpots.PutBack(avatar);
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
