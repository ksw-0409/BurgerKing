using BurgerCoop.MiniGames;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.Kitchen
{
    // WASD 이동. 탑다운이라 중력은 쓰지 않고, 장소/벽은 충돌체로 막는다.
    [RequireComponent(typeof(Rigidbody2D), typeof(PlayerAvatar))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private float speed = 6.5f;

        private Rigidbody2D body;
        private PlayerAvatar avatar;
        private InputAction move;

        public void SetSpeed(float value) => speed = value;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            avatar = GetComponent<PlayerAvatar>();

            body.gravityScale = 0f;
            body.freezeRotation = true;

            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
        }

        private void OnEnable() => move.Enable();
        private void OnDisable() => move.Disable();
        private void OnDestroy() => move.Dispose();

        private void FixedUpdate()
        {
            if (avatar.MovementLocked)
            {
                body.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 input = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
            body.linearVelocity = input * speed;

            // 미니게임 중이 아닐 때만 걷는지/서 있는지를 갱신한다
            if (avatar.Activity == PlayerActivity.Idle || avatar.Activity == PlayerActivity.Moving)
                avatar.SetActivity(input.sqrMagnitude > 0.01f ? PlayerActivity.Moving : PlayerActivity.Idle);
        }
    }
}
