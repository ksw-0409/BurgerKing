using System;
using System.IO;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Network
{
    // 미니게임 입력 기록(MiniGameLog)과 바이트 사이의 변환. MiniGameDone, MiniGameLeave 뒤에 붙는다.
    // 길이마다 상한을 둔다. 메시지 형식의 일부라 설정이 아니라 상수로 두며, 바꾸면 ProtocolVersion을 올린다.
    public static class MiniGameLogCodec
    {
        public const int MaxPattyRounds = 8;
        public const int MaxStackPushes = 64;
        public const int MaxDishBuckets = 4096;   // 0.1초 구간이라 약 7분. 한 판(3분)보다 길다
        public const int MaxChops = 256;

        public static void Write(BinaryWriter w, MiniGameLog log)
        {
            w.Write((byte)(log?.Type ?? MiniGameType.None));
            switch (log)
            {
                case BunLog bun:
                    w.Write(bun.PressTime);
                    break;
                case PattyLog patty:
                    WriteTimes(w, patty.PressTimes, MaxPattyRounds);
                    break;
                case StackLog stack:
                    w.Write(stack.TimedOut);
                    int pushes = Math.Min(stack.Pushes.Count, MaxStackPushes);
                    w.Write((ushort)pushes);
                    for (int i = 0; i < pushes; i++)
                    {
                        w.Write((byte)stack.Pushes[i].Type);
                        w.Write(stack.Pushes[i].Time);
                    }
                    break;
                case DishLog dish:
                    w.Write(dish.Plates);
                    w.Write(dish.PlaySeconds);
                    int buckets = Math.Min(Math.Min(dish.Frames.Count, dish.Distances.Count), MaxDishBuckets);
                    w.Write((ushort)buckets);
                    for (int i = 0; i < buckets; i++)
                    {
                        w.Write((ushort)Math.Max(0, Math.Min(dish.Frames[i], ushort.MaxValue)));
                        w.Write(dish.Distances[i]);
                    }
                    break;
                case PrepLog prep:
                    WriteTimes(w, prep.PressTimes, MaxChops);
                    break;
            }
        }

        // 기록이 없거나(종류 0), 모르는 종류이거나, 길이가 상한을 넘으면 null이다.
        // 깨진 기록 때문에 메시지 전체를 버리면 세션이 닫히지 않으므로, 결과는 받고 기록만 없는 것으로 본다.
        public static MiniGameLog TryRead(BinaryReader r)
        {
            try
            {
                return Read(r);
            }
            catch (Exception e) when (e is EndOfStreamException || e is IOException)
            {
                return null;
            }
        }

        private static MiniGameLog Read(BinaryReader r)
        {
            switch ((MiniGameType)r.ReadByte())
            {
                case MiniGameType.Bun:
                    return new BunLog { PressTime = r.ReadSingle() };
                case MiniGameType.Patty:
                    var patty = new PattyLog();
                    ReadTimes(r, patty.PressTimes, MaxPattyRounds);
                    return patty;
                case MiniGameType.Stack:
                    var stack = new StackLog { TimedOut = r.ReadBoolean() };
                    int pushes = ReadCount(r, MaxStackPushes);
                    for (int i = 0; i < pushes; i++)
                    {
                        var type = (IngredientType)r.ReadByte();
                        if (!Enum.IsDefined(typeof(IngredientType), type)) throw new IOException("unknown ingredient");
                        stack.Pushes.Add(new StackPush(type, r.ReadSingle()));
                    }
                    return stack;
                case MiniGameType.Dish:
                    var dish = new DishLog { Plates = r.ReadInt32(), PlaySeconds = r.ReadSingle() };
                    int buckets = ReadCount(r, MaxDishBuckets);
                    for (int i = 0; i < buckets; i++)
                    {
                        dish.Frames.Add(r.ReadUInt16());
                        dish.Distances.Add(r.ReadSingle());
                    }
                    return dish;
                case MiniGameType.Prep:
                    var prep = new PrepLog();
                    ReadTimes(r, prep.PressTimes, MaxChops);
                    return prep;
                default:
                    return null;
            }
        }

        private static void WriteTimes(BinaryWriter w, System.Collections.Generic.List<float> times, int max)
        {
            int count = Math.Min(times.Count, max);
            w.Write((ushort)count);
            for (int i = 0; i < count; i++) w.Write(times[i]);
        }

        private static void ReadTimes(BinaryReader r, System.Collections.Generic.List<float> times, int max)
        {
            int count = ReadCount(r, max);
            for (int i = 0; i < count; i++) times.Add(r.ReadSingle());
        }

        private static int ReadCount(BinaryReader r, int max)
        {
            int count = r.ReadUInt16();
            if (count > max) throw new IOException($"log too long: {count} > {max}");
            return count;
        }
    }
}
