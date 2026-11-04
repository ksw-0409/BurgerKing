using System.Collections.Generic;
using BurgerCoop.Kitchen;

namespace BurgerCoop.Core
{
    public enum StationId : byte
    {
        Order = 0,
        Bun = 1,
        Patty = 2,
        Stack = 3,
        Dish = 4,
        Prep = 5,
        Serve = 6,
    }

    // 상호작용 요청에 대한 판정. 호스트가 만들어 요청한 플레이어에게 돌려준다.
    public struct InteractOutcome
    {
        public bool Accepted;
        public string Reason;      // 거절 사유
        public string Notice;      // 수락 시 띄울 안내 문구
        public int SessionId;      // 미니게임을 여는 경우의 세션 번호
        public int OrderId;
        public int Amount;         // 설거지: 닦을 접시 수, 손질: 다질 인분 수
        public bool HasServe;
        public ServeResult Serve;

        public static InteractOutcome Reject(string reason) => new InteractOutcome { Reason = reason };
    }

    // 장소 규칙과 미니게임 세션을 관리한다. 호스트에서만 실행하며, 클라이언트는 결과만 받는다.
    public class KitchenRules
    {
        private class Session
        {
            public int PlayerId;
            public StationId Station;
            public Order Order;
        }

        private readonly KitchenState state;
        private readonly Dictionary<int, Session> sessions = new Dictionary<int, Session>();
        private int nextSessionId = 1;

        public KitchenRules(KitchenState state)
        {
            this.state = state;
        }

        // 지금 그 장소를 쓸 수 없는 이유. 쓸 수 있으면 null. 클라이언트도 프롬프트 표시에 같은 규칙을 쓴다.
        public static string UnavailableReason(KitchenState state, StationId station)
        {
            switch (station)
            {
                case StationId.Order:
                    if (state.PendingTickets <= 0) return "NO TICKET WAITING";
                    return state.HasOrderRoom ? null : "TOO MANY ORDERS - FINISH SOME FIRST";
                case StationId.Bun:
                    return state.AnyWaiting(OrderStep.Bun) ? null : "NO ORDER NEEDS A BUN";
                case StationId.Patty:
                    return state.AnyWaiting(OrderStep.Patty) ? null : "NO ORDER NEEDS A PATTY";
                case StationId.Stack:
                    if (!state.AnyWaiting(OrderStep.Stack)) return "NEED BUN + PATTY FIRST";
                    if (state.CleanPlates <= 0) return "NO CLEAN PLATE - WASH DISHES";
                    return state.PrepServings <= 0 ? "NO PREPPED VEGGIES - CHOP FIRST" : null;
                case StationId.Dish:
                    return state.DirtyPlates > 0 ? null : "NO DIRTY PLATES";
                case StationId.Prep:
                    return state.PrepMissing > 0 ? null : "VEGGIES ARE FULL";
                case StationId.Serve:
                    return state.AnyReadyToServe() ? null : "NOTHING READY TO SERVE";
                default:
                    return "UNKNOWN STATION";
            }
        }

        public InteractOutcome Interact(int playerId, StationId station)
        {
            string reason = UnavailableReason(state, station);
            if (reason != null) return InteractOutcome.Reject(reason);

            switch (station)
            {
                case StationId.Order: return TakeTicket();
                case StationId.Serve: return Serve();
                case StationId.Bun: return ClaimStep(playerId, station, OrderStep.Bun);
                case StationId.Patty: return ClaimStep(playerId, station, OrderStep.Patty);
                case StationId.Stack: return ClaimStep(playerId, station, OrderStep.Stack);
                case StationId.Dish: return OpenExclusive(playerId, station, state.DirtyPlates, "SINK IN USE");
                case StationId.Prep: return OpenExclusive(playerId, station, state.PrepMissing, "CUTTING BOARD IN USE");
                default: return InteractOutcome.Reject("UNKNOWN STATION");
            }
        }

        // 미니게임을 끝까지 했다. 세션 주인이 아니면 무시한다. 돌려주는 문구는 그 플레이어에게 보여줄 내용이다.
        public string Complete(int playerId, int sessionId, int stars, int value)
        {
            if (!TryCloseSession(playerId, sessionId, out var session)) return null;

            switch (session.Station)
            {
                case StationId.Dish:
                    return $"WASHED {state.RecoverPlates(value)} PLATE(S)";
                case StationId.Prep:
                    return $"CHOPPED {state.AddPrep(value)} SERVING(S)";
                default:
                    OrderStep step = StepOf(session.Station);
                    state.CompleteStep(session.Order, step, stars);
                    return $"#{session.Order.Id} {step.ToString().ToUpper()}  {session.Order.StarsOf(step)}/3 STARS";
            }
        }

        // 도중에 나갔다. 설거지와 손질은 마친 만큼 반영하고, 주문 단계는 선점을 되돌린다.
        public string Leave(int playerId, int sessionId, int partialValue)
        {
            if (!TryCloseSession(playerId, sessionId, out var session)) return null;

            switch (session.Station)
            {
                case StationId.Dish:
                    int recovered = state.RecoverPlates(partialValue);
                    return recovered > 0 ? $"WASHED {recovered} PLATE(S), {state.DirtyPlates} LEFT" : "LEFT THE SINK";
                case StationId.Prep:
                    int added = state.AddPrep(partialValue);
                    return added > 0 ? $"CHOPPED {added} SERVING(S)" : "LEFT THE CUTTING BOARD";
                default:
                    state.ReleaseClaim(session.Order, StepOf(session.Station));
                    return null;
            }
        }

        private InteractOutcome TakeTicket()
        {
            if (!state.TryTakeTicket(out Order order)) return InteractOutcome.Reject("NO TICKET WAITING");
            return new InteractOutcome { Accepted = true, OrderId = order.Id, Notice = $"ORDER #{order.Id} TAKEN" };
        }

        private InteractOutcome Serve()
        {
            if (!state.TryServe(out ServeResult result)) return InteractOutcome.Reject("NOTHING READY TO SERVE");
            return new InteractOutcome { Accepted = true, OrderId = result.OrderId, HasServe = true, Serve = result };
        }

        private InteractOutcome ClaimStep(int playerId, StationId station, OrderStep step)
        {
            switch (state.TryClaim(step, out Order order))
            {
                case ClaimResult.Ok:
                    int id = OpenSession(playerId, station, order);
                    return new InteractOutcome { Accepted = true, SessionId = id, OrderId = order.Id };
                case ClaimResult.NoCleanPlate:
                    return InteractOutcome.Reject("NO CLEAN PLATE - WASH DISHES");
                case ClaimResult.NoPrep:
                    return InteractOutcome.Reject("NO PREPPED VEGGIES - CHOP FIRST");
                default:
                    return InteractOutcome.Reject("NO ORDER WAITING");
            }
        }

        // 설거지와 손질은 주문 선점이 없어, 둘이 같은 접시와 인분을 중복으로 처리하지 않게 한 번에 한 명만 받는다.
        private InteractOutcome OpenExclusive(int playerId, StationId station, int amount, string inUseReason)
        {
            foreach (var session in sessions.Values)
                if (session.Station == station) return InteractOutcome.Reject(inUseReason);

            return new InteractOutcome
            {
                Accepted = true,
                SessionId = OpenSession(playerId, station, null),
                Amount = amount,
            };
        }

        private int OpenSession(int playerId, StationId station, Order order)
        {
            int id = nextSessionId++;
            sessions[id] = new Session { PlayerId = playerId, Station = station, Order = order };
            return id;
        }

        private bool TryCloseSession(int playerId, int sessionId, out Session session)
        {
            if (!sessions.TryGetValue(sessionId, out session) || session.PlayerId != playerId) return false;

            sessions.Remove(sessionId);
            return true;
        }

        private static OrderStep StepOf(StationId station)
        {
            switch (station)
            {
                case StationId.Bun: return OrderStep.Bun;
                case StationId.Patty: return OrderStep.Patty;
                default: return OrderStep.Stack;
            }
        }
    }
}
