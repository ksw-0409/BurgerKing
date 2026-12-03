using System.Collections.Generic;

namespace BurgerCoop.MiniGames
{
    // 미니게임 입력 기록. 비호스트가 결과와 함께 보내고, 호스트가 같은 Logic으로 다시 계산해 결과를 확인한다.
    // 시각은 모두 Logic에 들어간 deltaTime의 누적값(초)이다. Time.time을 쓰면 Logic이 본 시간과 어긋나 재현이 맞지 않는다.
    public abstract class MiniGameLog
    {
        // 누르지 않고 시간이 다 됐다는 표시 (번 시간 초과, 패티가 한 바퀴 돌아 탐)
        public const float NoPress = -1f;

        public abstract MiniGameType Type { get; }
    }

    // 번: 게이지를 누른 시각 하나로 결과가 정해진다.
    public sealed class BunLog : MiniGameLog
    {
        public float PressTime = NoPress;

        public override MiniGameType Type => MiniGameType.Bun;
    }

    // 패티: 라운드마다 그 라운드가 시작된 뒤 누른 시각. 성공 구간은 호스트가 정한 시드로 다시 만든다.
    public sealed class PattyLog : MiniGameLog
    {
        public readonly List<float> PressTimes = new List<float>();

        public override MiniGameType Type => MiniGameType.Patty;
    }

    public struct StackPush
    {
        public IngredientType Type;
        public float Time;

        public StackPush(IngredientType type, float time)
        {
            Type = type;
            Time = time;
        }
    }

    // 쌓기: 받아들여진 재료를 쌓은 순서와 시각. 윗빵을 덮으면 마지막 항목이 윗빵이다.
    public sealed class StackLog : MiniGameLog
    {
        public readonly List<StackPush> Pushes = new List<StackPush>();
        public bool TimedOut;

        public override MiniGameType Type => MiniGameType.Stack;
    }

    // 설거지: 일정 길이 구간마다 문지른 프레임 수와 인정된 거리의 합. 프레임마다 보내면 너무 커서 구간으로 묶는다.
    public sealed class DishLog : MiniGameLog
    {
        public const float BucketSeconds = 0.1f;

        public int Plates;          // 설거지통에 넣은 접시 수 (들고 온 사람이 정한다. 검증 범위 밖)
        public float PlaySeconds;   // 미니게임이 돈 시간
        public readonly List<int> Frames = new List<int>();
        public readonly List<float> Distances = new List<float>();

        public override MiniGameType Type => MiniGameType.Dish;

        // 이번 프레임에 인정된 거리를 시각에 맞는 구간에 더한다.
        public void AddFrame(float time, float counted)
        {
            int bucket = time <= 0f ? 0 : (int)(time / BucketSeconds);
            while (Frames.Count <= bucket)
            {
                Frames.Add(0);
                Distances.Add(0f);
            }
            Frames[bucket]++;
            Distances[bucket] += counted;
        }
    }

    // 재료 손질: 받아들여진 칼질의 시각.
    public sealed class PrepLog : MiniGameLog
    {
        public readonly List<float> PressTimes = new List<float>();

        public override MiniGameType Type => MiniGameType.Prep;
    }
}
