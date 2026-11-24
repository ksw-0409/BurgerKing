using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 고를 수 있는 캐릭터. 2인 협동에서는 호스트(왼쪽 시작)가 Boy, 클라이언트(오른쪽 시작)가 Girl이다.
    public enum PlayerCharacter
    {
        Boy = 0,
        Girl = 1,
    }

    // 캐릭터가 바라보는 방향. 그림 파일 번호(1 앞, 2 왼쪽, 3 오른쪽, 4 뒤) 순서와 같다.
    public enum FacingDirection
    {
        Down = 0,
        Left = 1,
        Right = 2,
        Up = 3,
    }

    // 캐릭터 한 명의 그림 묶음. 방향마다 서 있는 그림 한 장과 걷기 프레임을 둔다.
    // Tools/Kitchen/Setup Player Art 메뉴가 그림을 채운다.
    [CreateAssetMenu(menuName = "BurgerCoop/Character Look", fileName = "CharacterLook")]
    public class CharacterLook : ScriptableObject
    {
        [System.Serializable]
        public class DirectionFrames
        {
            public Sprite idle;
            public Sprite[] walk = new Sprite[0];
        }

        public const int DirectionCount = 4;

        [Tooltip("Down, Left, Right, Up 순서")]
        [SerializeField] private DirectionFrames[] directions = new DirectionFrames[DirectionCount];
        [Tooltip("캐릭터 선택 창에 보여줄 앞모습")]
        [SerializeField] private Sprite portrait;
        [Tooltip("걷기 애니메이션 초당 프레임 수")]
        [SerializeField, Min(1f)] private float walkFps = 10f;

        public Sprite Portrait => portrait;
        public float WalkFps => walkFps;

        public Sprite Idle(FacingDirection facing) => Frames(facing)?.idle;

        public Sprite Walk(FacingDirection facing, int frame)
        {
            var frames = Frames(facing);
            if (frames == null || frames.walk == null || frames.walk.Length == 0) return Idle(facing);
            return frames.walk[frame % frames.walk.Length];
        }

        public int WalkFrameCount(FacingDirection facing)
        {
            var frames = Frames(facing);
            return frames?.walk?.Length ?? 0;
        }

        private DirectionFrames Frames(FacingDirection facing)
        {
            int index = (int)facing;
            return directions != null && index < directions.Length ? directions[index] : null;
        }

#if UNITY_EDITOR
        // 에디터 설정 메뉴에서 그림을 채울 때 쓴다.
        public void EditorAssign(FacingDirection facing, Sprite idle, Sprite[] walk)
        {
            if (directions == null || directions.Length != DirectionCount)
                directions = new DirectionFrames[DirectionCount];
            directions[(int)facing] = new DirectionFrames { idle = idle, walk = walk };
        }

        public void EditorAssignPortrait(Sprite sprite) => portrait = sprite;
#endif
    }
}
