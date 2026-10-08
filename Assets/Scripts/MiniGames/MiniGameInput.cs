using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.MiniGames
{
    // 미니게임 입력 소스. 로직은 Pressed 이벤트만 구독하므로 입력 방식을 쉽게 교체할 수 있다.
    public class MiniGameInput : MonoBehaviour
    {
        public event Action Pressed;

        private InputAction action;
        private float blockedUntil;

        // 지정한 시간 동안 입력을 무시한다. 다른 곳에서 쓴 같은 키가 이 미니게임에 바로 들어가는 것을 막는다.
        public void BlockFor(float seconds) => blockedUntil = Time.unscaledTime + seconds;

        private void Awake()
        {
            action = new InputAction("MiniGamePress", InputActionType.Button, "<Keyboard>/space");
            action.performed += OnPerformed;
        }

        private void OnEnable() => action.Enable();
        private void OnDisable() => action.Disable();

        private void OnDestroy()
        {
            action.performed -= OnPerformed;
            action.Dispose();
        }

        private void OnPerformed(InputAction.CallbackContext _)
        {
            if (Time.unscaledTime < blockedUntil) return;
            Pressed?.Invoke();
        }
    }
}
