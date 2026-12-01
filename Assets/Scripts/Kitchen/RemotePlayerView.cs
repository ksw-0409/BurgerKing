using System.Collections.Generic;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 상대 플레이어 표시. 받은 위치를 약간 늦게 재생해 패킷 사이를 부드럽게 잇는다.
    // 내 캐릭터가 부딪힐 수 있게 충돌체는 유지하고, 밀려나지 않도록 키네마틱으로 둔다.
    [RequireComponent(typeof(PlayerAvatar), typeof(Rigidbody2D))]
    public class RemotePlayerView : MonoBehaviour
    {
        // 상태 전송 간격(50ms)의 2배. 패킷 하나가 유실되어도 끊기지 않을 만큼 늦게 재생한다.
        private const float InterpolationDelay = 0.1f;
        private const int MaxSamples = 16;
        private const float ClockOffsetSmoothing = 0.1f;

        private readonly struct Sample
        {
            public readonly float Time;
            public readonly Vector2 Position;

            public Sample(float time, Vector2 position)
            {
                Time = time;
                Position = position;
            }
        }

        private readonly List<Sample> samples = new List<Sample>();
        private PlayerAvatar avatar;
        private Rigidbody2D body;
        private Vector2 target;
        private float clockOffset;   // 내 시계 - 상대 시계. 평균 전송 지연도 여기에 포함된다
        private bool hasClockOffset;

        // 이동 애니메이션에서 바라보는 방향으로 쓸 값
        public Vector2 MoveDirection { get; private set; }
        // 마지막으로 받은 위치(보간 전). 상대가 나갔을 때 다시 들어올 자리로 기억한다.
        public Vector2 LastReceivedPosition { get; private set; }
        public bool HasReceived => samples.Count > 0;

        private void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            target = body.position;
        }

        // sentAt은 상대 시계로 보낸 시각이다. 도착 시각으로 재생하면 네트워크 지터가 그대로 움직임에 보인다.
        public void Push(float sentAt, Vector2 position, Vector2 direction, PlayerActivity activity, ItemStack held)
        {
            float offset = Time.unscaledTime - sentAt;
            clockOffset = hasClockOffset ? Mathf.Lerp(clockOffset, offset, ClockOffsetSmoothing) : offset;
            hasClockOffset = true;

            LastReceivedPosition = position;
            samples.Add(new Sample(sentAt, position));
            if (samples.Count > MaxSamples) samples.RemoveAt(0);

            MoveDirection = direction;
            avatar.SetActivity(activity);   // 걷기 애니메이션은 PlayerSpriteAnimator가 활동과 MoveDirection으로 그린다
            avatar.SetHeld(held);           // 머리 위 아이콘은 HeldItemIcon이 그린다
        }

        // 다시 들어온 상대를 position에 놓는다. 새 프로그램은 시계 기준이 달라 이전 샘플과 시계 차이를 버린다.
        public void ResetTo(Vector2 position, ItemStack held)
        {
            samples.Clear();
            hasClockOffset = false;
            clockOffset = 0f;
            MoveDirection = Vector2.zero;
            LastReceivedPosition = position;
            target = position;
            body.position = position;
            transform.position = position;
            avatar.SetActivity(PlayerActivity.Idle);
            avatar.SetHeld(held);
        }

        private void Update()
        {
            if (samples.Count == 0) return;
            target = SampleAt(Time.unscaledTime - clockOffset - InterpolationDelay);
        }

        private void FixedUpdate() => body.MovePosition(target);

        private Vector2 SampleAt(float time)
        {
            for (int i = samples.Count - 1; i > 0; i--)
            {
                Sample older = samples[i - 1];
                Sample newer = samples[i];
                if (time < older.Time) continue;

                float span = newer.Time - older.Time;
                float t = span > 0f ? (time - older.Time) / span : 1f;
                return Vector2.Lerp(older.Position, newer.Position, t);
            }
            return samples[0].Position;
        }
    }
}
