using System;
using System.IO;
using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Network
{
    public enum NetMessageType : byte
    {
        PlayerState = 0,        // 비신뢰성: 위치, 방향, 활동, 든 물건
        InteractRequest = 1,    // 신뢰성: 클라이언트 -> 호스트
        MiniGameDone = 2,       // 신뢰성: 클라이언트 -> 호스트
        MiniGameLeave = 3,      // 신뢰성: 클라이언트 -> 호스트
        InteractResponse = 4,   // 신뢰성: 호스트 -> 클라이언트
        StateSnapshot = 5,      // 신뢰성: 호스트 -> 클라이언트
        Notify = 6,             // 신뢰성: 호스트 -> 클라이언트
        MatchStart = 7,         // 신뢰성: 호스트 -> 클라이언트
        ClientReady = 8,        // 신뢰성: 클라이언트 -> 호스트. 게임 씬을 다 불러왔다
        ItemRequest = 9,        // 신뢰성: 클라이언트 -> 호스트. 전달대/쌓기대에 놓거나 집는다
        ItemResponse = 10,      // 신뢰성: 호스트 -> 클라이언트
        MatchEnd = 11,          // 신뢰성: 호스트 -> 클라이언트. 제한 시간이 끝났다. 번 돈과 서빙한 버거 목록
        ClientHeld = 12,        // 신뢰성: 클라이언트 -> 호스트. 손의 물건과 자취. 나갔다 들어올 때 돌려주려고 호스트가 기록한다
        Alert = 13,             // 신뢰성: 호스트 -> 클라이언트. 메시지 HUD에 띄울 알림 종류(AlertKind) 하나
    }

    public enum ItemRequestMode : byte
    {
        UseSpot = 0,
        PutBack = 1,
    }

    public struct PlayerStateMessage
    {
        public float SentAt;   // 보낸 쪽 시계. 도착 간격이 들쭉날쭉해도 원래 간격으로 재생하는 데 쓴다
        public float X, Y;
        public float DirX, DirY;
        public PlayerActivity Activity;
        public ItemStack Held;

        // 물리 엔진에 NaN이 들어가면 오브젝트가 망가지므로 적용하기 전에 확인한다.
        public bool IsFinite =>
            float.IsFinite(SentAt) && float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(DirX) && float.IsFinite(DirY);
    }

    // 판 시작(재접속 포함) 때 호스트가 클라이언트에게 주는 시작 상태
    public struct MatchStartMessage
    {
        public float TimeLeft;   // 중간에 들어와도 남은 시간이 호스트와 같도록
        public float X, Y;           // 클라이언트를 놓을 자리
        public float HostX, HostY;   // 지금 호스트 캐릭터의 자리
        public ItemStack Held;
        public ItemSpot[] Trail;
        public bool Rejoin;

        public bool IsFinite =>
            float.IsFinite(TimeLeft) && float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(HostX) && float.IsFinite(HostY);
    }

    // 메시지와 바이트 배열 사이의 변환. 받는 쪽은 첫 바이트(NetMessageType)를 읽은 뒤 해당 Read를 부른다.
    public static class NetMessages
    {
        private delegate void Writer(BinaryWriter w);

        private static byte[] Build(NetMessageType type, Writer body = null)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write((byte)type);
                body?.Invoke(w);
                w.Flush();
                return stream.ToArray();
            }
        }

        public static byte[] PlayerState(PlayerStateMessage m) => Build(NetMessageType.PlayerState, w =>
        {
            w.Write(m.SentAt);
            w.Write(m.X);
            w.Write(m.Y);
            w.Write(m.DirX);
            w.Write(m.DirY);
            w.Write((byte)m.Activity);
            WriteStack(w, m.Held);
        });

        public static PlayerStateMessage ReadPlayerState(BinaryReader r) => new PlayerStateMessage
        {
            SentAt = r.ReadSingle(),
            X = r.ReadSingle(),
            Y = r.ReadSingle(),
            DirX = r.ReadSingle(),
            DirY = r.ReadSingle(),
            Activity = (PlayerActivity)r.ReadByte(),
            Held = ReadStack(r),
        };

        // 모르는 값은 빈손으로 본다. 없는 물건의 아이콘을 띄우지 않기 위해서다.
        public static CarryItem ReadCarryItem(BinaryReader r)
        {
            var item = (CarryItem)r.ReadByte();
            return System.Enum.IsDefined(typeof(CarryItem), item) ? item : CarryItem.None;
        }

        public static byte[] InteractRequest(int requestId, StationId station) => Build(NetMessageType.InteractRequest, w =>
        {
            w.Write(requestId);
            w.Write((byte)station);
        });

        // 물건 한 자리: 종류 1바이트 + 개수 1바이트 (접시도 255장을 넘지 않는다)
        private static void WriteStack(BinaryWriter w, ItemStack stack)
        {
            w.Write((byte)stack.Item);
            w.Write((byte)Math.Max(0, Math.Min(stack.Count, byte.MaxValue)));
        }

        public static ItemStack ReadStack(BinaryReader r)
        {
            CarryItem item = ReadCarryItem(r);
            return new ItemStack(item, r.ReadByte());
        }

        // mode: 자리를 쓰는지(UseSpot), Esc로 원래 자리에 되돌리는지(PutBack). 되돌릴 때 spot은 쓰지 않는다.
        public static byte[] ItemRequest(int requestId, ItemRequestMode mode, ItemSpot spot, ItemStack held, ItemSpot[] trail) =>
            Build(NetMessageType.ItemRequest, w =>
            {
                w.Write(requestId);
                w.Write((byte)mode);
                w.Write((byte)spot);
                WriteStack(w, held);
                WriteTrail(w, trail);
            });

        public static byte[] ItemResponse(int requestId, ItemOutcome o) => Build(NetMessageType.ItemResponse, w =>
        {
            w.Write(requestId);
            w.Write(o.Accepted);
            w.Write(o.Reason ?? "");
            WriteStack(w, o.Held);
            WriteTrail(w, o.Trail);
        });

        public static ItemOutcome ReadItemOutcome(BinaryReader r) => new ItemOutcome
        {
            Accepted = r.ReadBoolean(),
            Reason = NullIfEmpty(r.ReadString()),
            Held = ReadStack(r),
            Trail = ReadTrail(r),
        };

        private static void WriteTrail(BinaryWriter w, ItemSpot[] trail)
        {
            int length = trail == null ? 0 : Math.Min(trail.Length, ItemTrail.MaxLength);
            w.Write((byte)length);
            // 너무 길면 최근 자리를 남긴다
            for (int i = trail == null ? 0 : trail.Length - length; length > 0 && i < trail.Length; i++) w.Write((byte)trail[i]);
        }

        public static ItemSpot[] ReadTrail(BinaryReader r)
        {
            var trail = new ItemSpot[r.ReadByte()];
            for (int i = 0; i < trail.Length; i++) trail[i] = (ItemSpot)r.ReadByte();
            return trail;
        }

        // log: 호스트가 결과를 다시 계산할 입력 기록. 없으면 null (호스트는 거부한다)
        public static byte[] MiniGameDone(int sessionId, int stars, int value, MiniGameLog log) => Build(NetMessageType.MiniGameDone, w =>
        {
            w.Write(sessionId);
            w.Write(stars);
            w.Write(value);
            MiniGameLogCodec.Write(w, log);
        });

        // log: 설거지만 닦은 만큼을 확인하려고 보낸다. 나머지는 null
        public static byte[] MiniGameLeave(int sessionId, int partialValue, MiniGameLog log) => Build(NetMessageType.MiniGameLeave, w =>
        {
            w.Write(sessionId);
            w.Write(partialValue);
            MiniGameLogCodec.Write(w, log);
        });

        public static byte[] InteractResponse(int requestId, InteractOutcome o) => Build(NetMessageType.InteractResponse, w =>
        {
            w.Write(requestId);
            w.Write(o.Accepted);
            w.Write(o.Reason ?? "");
            w.Write(o.Notice ?? "");
            w.Write(o.SessionId);
            w.Write(o.OrderId);
            w.Write(o.Amount);
            w.Write(o.Seed);
            w.Write(o.HasServe);
            if (!o.HasServe) return;
            w.Write(o.Serve.OrderId);
            w.Write(o.Serve.TotalStars);
            w.Write((byte)o.Serve.Grade);
            w.Write(o.Serve.Payout);
            w.Write(o.Serve.Name ?? "");
        });

        public static InteractOutcome ReadInteractOutcome(BinaryReader r)
        {
            var o = new InteractOutcome
            {
                Accepted = r.ReadBoolean(),
                Reason = NullIfEmpty(r.ReadString()),
                Notice = NullIfEmpty(r.ReadString()),
                SessionId = r.ReadInt32(),
                OrderId = r.ReadInt32(),
                Amount = r.ReadInt32(),
                Seed = r.ReadInt32(),
                HasServe = r.ReadBoolean(),
            };
            if (o.HasServe)
            {
                int orderId = r.ReadInt32();
                int stars = r.ReadInt32();
                var grade = (BurgerGrade)r.ReadByte();
                int payout = r.ReadInt32();
                o.Serve = new ServeResult(orderId, stars, grade, payout, r.ReadString());
            }
            return o;
        }

        public static byte[] StateSnapshot(KitchenSnapshot s) => Build(NetMessageType.StateSnapshot, w =>
        {
            w.Write(s.Money);
            w.Write(s.CleanPlates);
            w.Write(s.DirtyPlates);
            w.Write(s.CleanPlatesOnPass);
            w.Write(s.DirtyPlatesOnPass);
            w.Write(s.ServedCount);

            w.Write((byte)s.PassSlots.Length);
            foreach (var stack in s.PassSlots) WriteStack(w, stack);
            w.Write((byte)s.Tray.Length);
            foreach (bool has in s.Tray) w.Write(has);
            w.Write((byte)s.Outputs.Length);
            foreach (var stack in s.Outputs) WriteStack(w, stack);

            w.Write((byte)s.Orders.Length);
            foreach (var o in s.Orders)
            {
                w.Write(o.Id);
                w.Write((short)o.MenuIndex);
                foreach (int star in o.Stars) w.Write((sbyte)star);
                foreach (bool claimed in o.Claimed) w.Write(claimed);
                w.Write(o.PlateReserved);
                w.Write(o.TrayReserved);
            }
        });

        public static KitchenSnapshot ReadStateSnapshot(BinaryReader r)
        {
            const int stepCount = 3;
            var s = new KitchenSnapshot
            {
                Money = r.ReadInt32(),
                CleanPlates = r.ReadInt32(),
                DirtyPlates = r.ReadInt32(),
                CleanPlatesOnPass = r.ReadInt32(),
                DirtyPlatesOnPass = r.ReadInt32(),
                ServedCount = r.ReadInt32(),
            };

            s.PassSlots = new ItemStack[r.ReadByte()];
            for (int i = 0; i < s.PassSlots.Length; i++) s.PassSlots[i] = ReadStack(r);
            s.Tray = new bool[r.ReadByte()];
            for (int i = 0; i < s.Tray.Length; i++) s.Tray[i] = r.ReadBoolean();
            s.Outputs = new ItemStack[r.ReadByte()];
            for (int i = 0; i < s.Outputs.Length; i++) s.Outputs[i] = ReadStack(r);

            s.Orders = new OrderSnapshot[r.ReadByte()];
            for (int i = 0; i < s.Orders.Length; i++)
            {
                var o = new OrderSnapshot
                {
                    Id = r.ReadInt32(),
                    MenuIndex = r.ReadInt16(),
                    Stars = new int[stepCount],
                    Claimed = new bool[stepCount],
                };
                for (int step = 0; step < stepCount; step++) o.Stars[step] = r.ReadSByte();
                for (int step = 0; step < stepCount; step++) o.Claimed[step] = r.ReadBoolean();
                o.PlateReserved = r.ReadBoolean();
                o.TrayReserved = r.ReadBoolean();
                s.Orders[i] = o;
            }
            return s;
        }

        public static byte[] Notify(string text) => Build(NetMessageType.Notify, w => w.Write(text));

        public static byte[] Alert(AlertKind kind) => Build(NetMessageType.Alert, w => w.Write((byte)kind));

        // 모르는 값이면 false. 알림 하나 때문에 연결을 끊지 않고 그 알림만 버린다.
        public static bool TryReadAlert(BinaryReader r, out AlertKind kind)
        {
            kind = (AlertKind)r.ReadByte();
            return Enum.IsDefined(typeof(AlertKind), kind);
        }

        // 버거 한 개에 6바이트(메뉴 번호, 별, 등급, 가격)라 신뢰성 패킷 하나(1200B)에 이 수까지 넉넉히 들어간다.
        // 3분에 이만큼 서빙할 일은 없지만, 넘으면 뒤쪽 기록만 빠지고 돈은 그대로 맞다.
        public const int MaxMatchEndBurgers = 180;

        public static byte[] MatchEnd(MatchResult result) => Build(NetMessageType.MatchEnd, w =>
        {
            int count = Math.Min(result.BurgerCount, MaxMatchEndBurgers);
            w.Write(result.Money);
            w.Write((short)count);
            for (int i = 0; i < count; i++)
            {
                ServeResult s = result.Served[i];
                w.Write((short)s.MenuIndex);
                w.Write((byte)s.TotalStars);
                w.Write((byte)s.Grade);
                w.Write((short)s.Payout);
            }
        });

        // 레시피 이름은 메뉴 번호로 되찾는다 (양쪽 메뉴가 같은지는 접속 때 확인했다).
        public static MatchResult ReadMatchEnd(BinaryReader r, Func<int, RecipeInfo> resolveRecipe, MatchGradeRules grades)
        {
            int money = r.ReadInt32();
            int count = r.ReadInt16();
            var served = new ServeResult[Math.Max(count, 0)];
            for (int i = 0; i < served.Length; i++)
            {
                int menuIndex = r.ReadInt16();
                int stars = r.ReadByte();
                var grade = (BurgerGrade)r.ReadByte();
                int payout = r.ReadInt16();
                served[i] = new ServeResult(i + 1, stars, grade, payout, resolveRecipe(menuIndex).Name, menuIndex);
            }
            return new MatchResult(money, served, grades);
        }

        public static byte[] MatchStart(MatchStartMessage m) => Build(NetMessageType.MatchStart, w =>
        {
            w.Write(m.TimeLeft);
            w.Write(m.X);
            w.Write(m.Y);
            w.Write(m.HostX);
            w.Write(m.HostY);
            WriteStack(w, m.Held);
            WriteTrail(w, m.Trail);
            w.Write(m.Rejoin);
        });

        public static MatchStartMessage ReadMatchStart(BinaryReader r) => new MatchStartMessage
        {
            TimeLeft = r.ReadSingle(),
            X = r.ReadSingle(),
            Y = r.ReadSingle(),
            HostX = r.ReadSingle(),
            HostY = r.ReadSingle(),
            Held = ReadStack(r),
            Trail = ReadTrail(r),
            Rejoin = r.ReadBoolean(),
        };

        public static byte[] ClientHeld(ItemStack held, ItemSpot[] trail) => Build(NetMessageType.ClientHeld, w =>
        {
            WriteStack(w, held);
            WriteTrail(w, trail);
        });

        public static byte[] ClientReady() => Build(NetMessageType.ClientReady);

        private static string NullIfEmpty(string text) => string.IsNullOrEmpty(text) ? null : text;
    }
}
