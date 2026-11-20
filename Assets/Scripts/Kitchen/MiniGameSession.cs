using System;
using BurgerCoop.MiniGames;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.Kitchen
{
    // MiniGameHost를 감싸서 플레이어를 잠그고 활동 상태를 바꾸고, 끝난 뒤 짧은 쿨다운을 둔다.
    // 번/패티/쌓기는 중간에 나갈 수 없고, 설거지처럼 onLeave를 넘긴 경우에만 Esc로 나갈 수 있다.
    public class MiniGameSession : MonoBehaviour
    {
        [SerializeField] private MiniGameHost host;
        [SerializeField] private KitchenSettings settings;

        private PlayerAvatar player;
        private Action<MiniGameResult> onResult;
        private Action<IMiniGame> onLeave;
        private float cooldownUntil;
        private InputAction leave;

        public bool IsPlaying => host.IsPlaying;

        // 새 상호작용을 받으면 안 되는 상태 (미니게임 중이거나 끝난 직후)
        public bool IsBlocked => host.IsPlaying || Time.unscaledTime < cooldownUntil;

        // Esc로 나갈 수 있는 미니게임인지 (HUD 안내용)
        public bool CanLeave => host.IsPlaying && onLeave != null;

        private void Awake()
        {
            leave = new InputAction("Leave", InputActionType.Button, "<Keyboard>/escape");
            leave.performed += OnLeavePressed;
            host.ResultReady += OnResult;
        }

        private void OnEnable() => leave.Enable();
        private void OnDisable() => leave.Disable();

        private void OnDestroy()
        {
            leave.performed -= OnLeavePressed;
            leave.Dispose();
            if (host != null) host.ResultReady -= OnResult;
        }

        // prefab을 띄운다. configure는 시작 전 설정 주입, onResult는 끝까지 마쳤을 때, onLeave는 Esc로 나갈 때(null이면 못 나감).
        public bool Begin(GameObject prefab, PlayerAvatar who, PlayerActivity activity,
                          Action<IMiniGame> configure, Action<MiniGameResult> onResult, Action<IMiniGame> onLeave = null)
        {
            if (IsBlocked) return false;

            player = who;
            this.onResult = onResult;
            this.onLeave = onLeave;

            player.SetMovementLocked(true);
            player.SetActivity(activity);

            if (!host.Play(prefab, configure, settings.minigameInputGuard))
            {
                Finish();
                return false;
            }
            return true;
        }

        private void OnResult(MiniGameResult result)
        {
            var callback = onResult;
            try { callback?.Invoke(result); }
            finally { Finish(); }
        }

        private void OnLeavePressed(InputAction.CallbackContext _)
        {
            if (!CanLeave) return;

            var callback = onLeave;
            try
            {
                callback?.Invoke(host.Current);   // 취소하기 전에 진행도를 읽어 간다 (취소는 완료 이벤트를 내지 않는다)
                host.CancelCurrent();
            }
            finally { Finish(); }
        }

        // 판이 끝났다. 하던 미니게임을 결과 없이 닫는다 (규칙도 이미 닫혀 있어 무엇을 보내도 반영되지 않는다).
        public void ForceEnd()
        {
            if (!host.IsPlaying) return;
            try { host.CancelCurrent(); }
            finally { Finish(); }
        }

        private void Finish()
        {
            if (player != null)
            {
                player.SetMovementLocked(false);
                player.SetActivity(PlayerActivity.Idle);
            }

            player = null;
            onResult = null;
            onLeave = null;
            cooldownUntil = Time.unscaledTime + settings.interactCooldown;
        }
    }
}
