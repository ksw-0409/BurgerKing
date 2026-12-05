using System.Collections.Generic;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Tests
{
    // 테스트용 입력 기록. 실제 미니게임처럼 프레임마다 Logic을 돌려 만든 정상 기록과, 원하는 시각을 적은 기록을 만든다.
    public static class HonestLogs
    {
        public const float Frame = 1f / 60f;

        // 번: 마커가 정중앙을 처음 지나는 시각 (0에서 출발해 속도 speed로 올라간다)
        public static float BunCenterTime(float speed) => 0.5f / speed;

        public static BunLog Bun(float pressTime) => new BunLog { PressTime = pressTime };

        // 번을 실제 미니게임처럼 프레임 단위로 돌리다가, target 시각을 처음 넘긴 프레임에 누른다.
        public static BunLog BunByFrames(BunGaugeLogic logic, float target, out int stars)
        {
            while (logic.Elapsed + Frame <= target) logic.Tick(Frame);
            var log = new BunLog { PressTime = logic.Elapsed };
            stars = logic.Press().stars;
            return log;
        }

        // 패티: 라운드마다 성공 구간 정중앙에서 누르는 기록을 프레임 단위로 만든다. 시드가 같으면 호스트와 구간이 같다.
        public static PattyLog PattyCenters(PattyGrillLogic logic, out int stars)
        {
            var log = new PattyLog();
            while (!logic.IsFinished)
            {
                logic.BeginRound();
                float roundTime = 0f;
                while (logic.NeedleAngle + logic.CurrentSpeed * Frame < logic.ZoneCenter)
                {
                    logic.Tick(Frame);
                    roundTime += Frame;
                }
                log.PressTimes.Add(roundTime);
                logic.Press();
            }
            stars = logic.Stars;
            return log;
        }

        public static PattyLog Patty(params float[] times)
        {
            var log = new PattyLog();
            log.PressTimes.AddRange(times);
            return log;
        }

        // 쌓기: 재료를 interval 간격으로 쌓는다. 윗빵을 넣으면 덮고 끝난다.
        public static StackLog Stack(float interval, params IngredientType[] pushes)
        {
            var log = new StackLog();
            for (int i = 0; i < pushes.Length; i++) log.Pushes.Add(new StackPush(pushes[i], (i + 1) * interval));
            return log;
        }

        // 설거지: (프레임 수, 인정 거리) 구간들
        public static DishLog Dish(int plates, params (int frames, float distance)[] buckets)
        {
            var log = new DishLog { Plates = plates };
            foreach (var (frames, distance) in buckets)
            {
                log.Frames.Add(frames);
                log.Distances.Add(distance);
            }
            log.PlaySeconds = buckets.Length * DishLog.BucketSeconds;
            return log;
        }

        // 설거지: 프레임마다 maxStep만큼 문질러 접시 plates장을 다 닦는 기록
        public static DishLog DishFull(int plates, float workPerPlate, float maxStep)
        {
            var log = new DishLog { Plates = plates };
            float remaining = plates * workPerPlate;
            float time = 0f;
            while (remaining > 0f)
            {
                float counted = remaining < maxStep ? remaining : maxStep;
                log.AddFrame(time, counted);
                remaining -= counted;
                time += Frame;
            }
            log.PlaySeconds = time;
            return log;
        }

        public static PrepLog Prep(int presses, float interval)
        {
            var log = new PrepLog();
            for (int i = 0; i < presses; i++) log.PressTimes.Add((i + 1) * interval);
            return log;
        }

        public static IReadOnlyList<IngredientType> Recipe(params IngredientType[] items) => items;
    }
}
