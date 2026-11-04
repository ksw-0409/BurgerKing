using System.IO;
using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Network
{
    public enum NetMessageType : byte
    {
        PlayerState = 0,        // 비신뢰성: 위치, 방향, 활동
        InteractRequest = 1,    // 신뢰성: 클라이언트 -> 호스트
        MiniGameDone = 2,       // 신뢰성: 클라이언트 -> 호스트
        MiniGameLeave = 3,      // 신뢰성: 클라이언트 -> 호스트
        InteractResponse = 4,   // 신뢰성: 호스트 -> 클라이언트
        StateSnapshot = 5,      // 신뢰성: 호스트 -> 클라이언트
        Notify = 6,             // 신뢰성: 호스트 -> 클라이언트
        MatchStart = 7,         // 신뢰성: 호스트 -> 클라이언트
        ClientReady = 8,        // 신뢰성: 클라이언트 -> 호스트. 게임 씬을 다 불러왔다
    }

    public struct PlayerStateMessage
    {
        public float SentAt;   // 보낸 쪽 시계. 도착 간격이 들쭉날쭉해도 원래 간격으로 재생하는 데 쓴다
        public float X, Y;
        public float DirX, DirY;
        public PlayerActivity Activity;

        // 물리 엔진에 NaN이 들어가면 오브젝트가 망가지므로 적용하기 전에 확인한다.
        public bool IsFinite =>
            float.IsFinite(SentAt) && float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(DirX) && float.IsFinite(DirY);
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
        });

        public static PlayerStateMessage ReadPlayerState(BinaryReader r) => new PlayerStateMessage
        {
            SentAt = r.ReadSingle(),
            X = r.ReadSingle(),
            Y = r.ReadSingle(),
            DirX = r.ReadSingle(),
            DirY = r.ReadSingle(),
            Activity = (PlayerActivity)r.ReadByte(),
        };

        public static byte[] InteractRequest(int requestId, StationId station) => Build(NetMessageType.InteractRequest, w =>
        {
            w.Write(requestId);
            w.Write((byte)station);
        });

        public static byte[] MiniGameDone(int sessionId, int stars, int value) => Build(NetMessageType.MiniGameDone, w =>
        {
            w.Write(sessionId);
            w.Write(stars);
            w.Write(value);
        });

        public static byte[] MiniGameLeave(int sessionId, int partialValue) => Build(NetMessageType.MiniGameLeave, w =>
        {
            w.Write(sessionId);
            w.Write(partialValue);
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
            w.Write(s.PrepServings);
            w.Write(s.ServedCount);

            w.Write((byte)s.Tickets.Length);
            foreach (int ticket in s.Tickets) w.Write((short)ticket);

            w.Write((byte)s.Orders.Length);
            foreach (var o in s.Orders)
            {
                w.Write(o.Id);
                w.Write((short)o.MenuIndex);
                foreach (int star in o.Stars) w.Write((sbyte)star);
                foreach (bool claimed in o.Claimed) w.Write(claimed);
                w.Write(o.PlateReserved);
                w.Write(o.PrepReserved);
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
                PrepServings = r.ReadInt32(),
                ServedCount = r.ReadInt32(),
            };

            s.Tickets = new int[r.ReadByte()];
            for (int i = 0; i < s.Tickets.Length; i++) s.Tickets[i] = r.ReadInt16();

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
                o.PrepReserved = r.ReadBoolean();
                s.Orders[i] = o;
            }
            return s;
        }

        public static byte[] Notify(string text) => Build(NetMessageType.Notify, w => w.Write(text));

        public static byte[] MatchStart() => Build(NetMessageType.MatchStart);

        public static byte[] ClientReady() => Build(NetMessageType.ClientReady);

        private static string NullIfEmpty(string text) => string.IsNullOrEmpty(text) ? null : text;
    }
}
