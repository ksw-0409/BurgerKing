using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 캐릭터 그림을 이동 방향과 활동에 맞춰 바꾼다. 걸을 때는 걷기 프레임을 돌리고, 그 외에는 서 있는 그림을 보인다.
    // 프레임만 넘기는 단순한 애니메이션이라 Animator 대신 직접 바꾼다. 캐릭터 교체는 CharacterLook 교체로 끝난다.
    // 내 캐릭터는 Rigidbody2D 속도로, 상대 캐릭터는 받은 이동 방향(RemotePlayerView)으로 방향을 정한다.
    [RequireComponent(typeof(PlayerAvatar))]
    public class PlayerSpriteAnimator : MonoBehaviour
    {
        // 이보다 느리면 방향을 바꾸지 않는다. 멈출 때 마지막 방향을 유지하기 위해서다.
        private const float MinDirectionSpeedSqr = 0.01f;

        [SerializeField] private SpriteRenderer body;
        [SerializeField] private CharacterLook boy;
        [SerializeField] private CharacterLook girl;
        [SerializeField] private PlayerCharacter character = PlayerCharacter.Boy;

        private PlayerAvatar avatar;
        private Rigidbody2D rigidBody;
        private RemotePlayerView remote;
        private FacingDirection facing = FacingDirection.Down;
        private float walkTime;

        public PlayerCharacter Character => character;
        private CharacterLook Look => character == PlayerCharacter.Girl ? girl : boy;

        public void SetCharacter(PlayerCharacter value)
        {
            character = value;
            Refresh();
        }

        private void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();
            rigidBody = GetComponent<Rigidbody2D>();
        }

        private void Start() => Refresh();

        private void Update()
        {
            UpdateFacing(CurrentDirection());

            if (avatar.Activity == PlayerActivity.Moving) walkTime += Time.deltaTime;
            else walkTime = 0f;

            Refresh();
        }

        private Vector2 CurrentDirection()
        {
            // 상대 캐릭터는 NetworkGame이 생성 직후 붙이므로 Awake에서 찾지 못할 수 있다.
            if (remote == null) remote = GetComponent<RemotePlayerView>();
            if (remote != null) return remote.MoveDirection;
            return rigidBody != null ? rigidBody.linearVelocity : Vector2.zero;
        }

        // 가로/세로 중 큰 축으로 네 방향을 고른다. 거의 멈춰 있으면 바라보던 방향을 유지한다.
        private void UpdateFacing(Vector2 direction)
        {
            if (direction.sqrMagnitude < MinDirectionSpeedSqr) return;

            if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
                facing = direction.x < 0f ? FacingDirection.Left : FacingDirection.Right;
            else
                facing = direction.y < 0f ? FacingDirection.Down : FacingDirection.Up;
        }

        private void Refresh()
        {
            var look = Look;
            if (body == null || look == null) return;

            Sprite sprite = avatar != null && avatar.Activity == PlayerActivity.Moving
                ? look.Walk(facing, Mathf.FloorToInt(walkTime * look.WalkFps))
                : look.Idle(facing);
            if (sprite != null) body.sprite = sprite;
        }
    }
}
