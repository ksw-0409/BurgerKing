using System;
using System.Collections.Generic;
using BurgerCoop.Kitchen;

namespace BurgerCoop.Core
{
    public enum StationId : byte
    {
        Order = 0,   // 주문은 이제 자동으로 생겨 쓰지 않는다. 번호가 메시지에 실리므로 다른 값이 밀리지 않게 남겨 둔다.
        Bun = 1,
        Patty = 2,
        Stack = 3,
        Dish = 4,
        Prep = 5,
        Serve = 6,
    }

    // E로 물건을 놓고 집는 공용 자리. 번호가 메시지에 실리므로 값을 바꾸지 말고 뒤에 추가한다.
    // 전달대 칸은 Pass0부터 차례로 번호를 붙인다.
    public enum ItemSpot : byte
    {
        Tray = 0,          // 쌓기대: 번, 야채, 패티를 놓기만 한다
        BunOutput = 1,     // 조리대 위 결과물: 집기만 한다
        PattyOutput = 2,
        PrepOutput = 3,
        StackOutput = 4,
        DishOutput = 5,    // 싱크대 위 깨끗한 접시
        PlateReturn = 6,   // 반환구: 더러운 접시를 전부 집거나 되돌린다
        CleanPlatePass = 7,   // 중앙 깨끗한 접시 전달대: 깨끗한 접시만 여러 장 놓고 전부 집는다
        DirtyPlatePass = 8,   // 중앙 더러운 접시 전달대: 더러운 접시만
        Storage = 15,      // 창고. 물건 자취(ItemTrail)에만 쓴다. 되돌리면 손만 비운다
        Pass0 = 16,        // 중앙 전달대 첫 칸 (칸 수만큼 이어진다)
    }

    // 물건 놓기/집기 요청에 대한 판정. Held는 수락됐을 때 요청한 플레이어의 손에 남을 물건이다.
    public struct ItemOutcome
    {
        public bool Accepted;
        public string Reason;
        public ItemStack Held;
        public ItemSpot[] Trail;   // 손에 남은 물건이 거쳐 온 자리 (Esc로 되돌릴 곳). 빈손이면 비어 있다

        public static ItemOutcome Reject(string reason) => new ItemOutcome { Reason = reason };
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
        private const int PrepServingsPerChop = 1;   // 들고 온 야채 하나가 1인분이다
        private const string NeedTrayReason = "NEED BUN + VEGGIES + PATTY ON THE TRAY";
        public const string TrayTakesReason = "TRAY TAKES BUN, VEGGIES, PATTY, PLATES ONLY";
        public const string CantPutBackReason = "CAN'T PUT IT BACK - SPOT TAKEN";
        public const string PlatesGoOnPlatePassReason = "PUT PLATES ON THE PLATE PASS";
        private const string NoCleanPlateReason = "NO CLEAN PLATE ON THE STACK";
        private const int MaxPlatesPerWash = 64;   // 한 번에 닦을 수 있는 접시 수의 상한
        public const string ClosedReason = "KITCHEN CLOSED";
        public const string ResultRejectedText = "RESULT REJECTED";

        private class Session
        {
            public int PlayerId;
            public StationId Station;
            public Order Order;
            public int Plates;        // 설거지: 들고 온 더러운 접시 수. 닦은 접시 수는 이 값을 넘을 수 없다
            public double OpenedAt;   // 결과가 너무 빨리 오지 않았는지 보려고 연 시각을 기록한다
        }

        private readonly KitchenState state;
        private readonly int minPattyStars;
        private readonly MiniGameLimits limits;
        private readonly Func<double> clock;
        private readonly Dictionary<int, Session> sessions = new Dictionary<int, Session>();
        // 공용 자리에 놓인 물건이 그 전에 거쳐 온 자리. 집은 사람의 손으로 이어 준다. 호스트만 알면 된다.
        private readonly Dictionary<ItemSpot, ItemSpot[]> spotTrails = new Dictionary<ItemSpot, ItemSpot[]>();
        private int nextSessionId = 1;

        // 미니게임 결과를 검증에서 버렸다 (플레이어 번호, 장소, 사유). 규칙은 Unity에 의존하지 않으므로 로그는 받는 쪽이 남긴다.
        public event Action<int, StationId, string> ResultRejected;

        // minPattyStars: 이 별 수보다 적게 구운 패티는 버려지고 주문은 다시 패티를 기다린다
        // limits: 미니게임 최소 소요 시간. 기본값은 검사하지 않는다
        // clock: 초 단위 현재 시각. 없으면 시간이 흐르지 않는 것으로 본다(테스트용)
        public KitchenRules(KitchenState state, int minPattyStars = 2, MiniGameLimits limits = default, Func<double> clock = null)
        {
            this.state = state;
            this.minPattyStars = minPattyStars;
            this.limits = limits;
            this.clock = clock ?? (() => 0);
        }

        // 그 장소를 쓰려면 손에 들고 있어야 하는 물건. 손 조건이 없으면 None.
        // 클라이언트 프롬프트와 호스트 판정이 같은 규칙을 쓰도록 여기에 둔다.
        public static CarryItem RequiredItem(StationId station)
        {
            switch (station)
            {
                case StationId.Bun: return CarryItem.Bun;
                case StationId.Patty: return CarryItem.Meat;
                case StationId.Prep: return CarryItem.Veggie;
                case StationId.Dish: return CarryItem.DirtyPlate;
                case StationId.Serve: return CarryItem.Burger;
                default: return CarryItem.None;
            }
        }

        // 손에 든 물건으로 그 장소를 쓸 수 없는 이유. 쓸 수 있으면 null.
        public static string MissingItemReason(StationId station, ItemStack held)
        {
            CarryItem required = RequiredItem(station);
            if (required == CarryItem.None || (held.Item == required && !held.IsEmpty)) return null;

            switch (station)
            {
                case StationId.Bun: return "NEED A BUN - PRESS E AT BUN STORAGE";
                case StationId.Patty: return "NEED MEAT - TAKE IT FROM THE PASS";
                case StationId.Prep: return "NEED VEGGIES - PRESS E AT VEGGIE STORAGE";
                case StationId.Dish: return "NEED DIRTY PLATES - TAKE THEM FROM THE RETURN";
                case StationId.Serve: return "NEED A BURGER - TAKE IT FROM THE STACK";
                default: return $"NEED {CarryItemNames.Of(required)}";
            }
        }

        public static bool IsRuinedPatty(int stars, int minPattyStars) => stars < minPattyStars;

        // 지금 그 장소를 쓸 수 없는 이유. 쓸 수 있으면 null. 클라이언트도 프롬프트 표시에 같은 규칙을 쓴다.
        public static string UnavailableReason(KitchenState state, StationId station)
        {
            // 조리대 위 결과물 칸은 하나다. 앞 결과물을 집어 가야 다시 쓸 수 있다.
            CarryItem waiting = state.OutputOf(station);
            if (waiting != CarryItem.None) return $"TAKE THE {CarryItemNames.Of(waiting)} FIRST";

            switch (station)
            {
                case StationId.Bun:
                    return state.AnyWaiting(OrderStep.Bun) ? null : "NO ORDER NEEDS A BUN";
                case StationId.Patty:
                    return state.AnyWaiting(OrderStep.Patty) ? null : "NO ORDER NEEDS A PATTY";
                case StationId.Stack:
                    if (!state.AnyWaiting(OrderStep.Stack)) return "NEED BUN + PATTY FIRST";
                    if (state.CleanPlates <= 0) return NoCleanPlateReason;
                    return state.TrayFull ? null : NeedTrayReason;
                case StationId.Dish:
                    return null;   // 더러운 접시를 들고 오면 된다 (손 조건은 장소가 본다)
                case StationId.Prep:
                    return null;   // 들고 온 야채만 있으면 된다 (손 조건은 장소가 본다)
                case StationId.Serve:
                    return state.AnyReadyToServe() ? null : "NOTHING READY TO SERVE";
                default:
                    return "UNKNOWN STATION";
            }
        }

        // held: 요청한 플레이어의 손. 호스트가 기억하는 값을 넘긴다(클라이언트가 보낸 값은 믿지 않는다).
        public InteractOutcome Interact(int playerId, StationId station, ItemStack held)
        {
            if (state.IsClosed) return InteractOutcome.Reject(ClosedReason);
            // 클라이언트 프롬프트(Station.CanInteract)와 같은 순서로 본다: 주방 규칙, 그다음 손
            string reason = UnavailableReason(state, station) ?? MissingItemReason(station, held);
            if (reason != null) return InteractOutcome.Reject(reason);

            // 결과물 칸이 조리대마다 하나라, 결과물이 나오는 조리대는 한 번에 한 명만 쓴다
            if (ProducesOutput(station) && IsInUse(station)) return InteractOutcome.Reject(InUseReason(station));

            switch (station)
            {
                case StationId.Serve: return Serve();
                case StationId.Bun: return ClaimStep(playerId, station, OrderStep.Bun);
                case StationId.Patty: return ClaimStep(playerId, station, OrderStep.Patty);
                case StationId.Stack: return ClaimStep(playerId, station, OrderStep.Stack);
                // 닦을 접시 수는 손에 든 더러운 접시 수로 호스트가 정한다
                case StationId.Dish:
                    return OpenExclusive(playerId, station, Math.Min(held.Count, MaxPlatesPerWash), "SINK IN USE");
                // 손질은 들고 온 야채 하나로 1인분만 다진다
                case StationId.Prep: return OpenExclusive(playerId, station, PrepServingsPerChop, InUseReason(station));
                default: return InteractOutcome.Reject("UNKNOWN STATION");
            }
        }

        // 미니게임을 끝까지 했다. 세션 주인이 아니면 무시한다. 돌려주는 문구는 그 플레이어에게 보여줄 내용이다.
        // value(설거지의 닦은 접시 수)는 믿지 않는다. 설거지는 끝까지 했으므로 들고 온 접시를 모두 닦은 것으로 본다.
        public string Complete(int playerId, int sessionId, int stars, int value)
        {
            // 판이 끝난 뒤 도착한 결과는 반영하지 않는다 (결과창 숫자가 바뀌지 않게)
            if (state.IsClosed) return null;
            if (!TryCloseSession(playerId, sessionId, out var session)) return null;

            string violation = CheckResult(session, stars, session.Plates);
            if (violation != null)
            {
                // 결과를 버리고 나간 것과 같게 처리한다. 주문 선점은 풀리고 들고 온 재료는 돌려주지 않는다.
                Discard(session);
                ResultRejected?.Invoke(playerId, session.Station, violation);
                return ResultRejectedText;
            }

            switch (session.Station)
            {
                case StationId.Dish:
                    return WashPlates(session.Plates);
                case StationId.Prep:
                    state.SetOutput(StationId.Prep, CarryItem.ChoppedVeggie);   // 도마 위에 남아 E로 집어 간다
                    return "CHOPPED VEGGIES";
                case StationId.Patty when IsRuinedPatty(stars, minPattyStars):
                    state.ReleaseClaim(session.Order, OrderStep.Patty);
                    return "PATTY RUINED - GRILL A NEW ONE";
                default:
                    OrderStep step = StepOf(session.Station);
                    if (!state.CompleteStep(session.Order, step, stars)) return null;
                    state.SetOutput(session.Station, ProductOf(session.Station));
                    return $"#{session.Order.Id} {step.ToString().ToUpper()}  {session.Order.StarsOf(step)}/3 STARS";
            }
        }

        public string Leave(int playerId, int sessionId, int partialValue) => Leave(playerId, sessionId, partialValue, out _);

        // 도중에 나갔다. 설거지는 마친 만큼 반영하고, 주문 단계는 선점을 되돌린다. 손질은 다 다져야 인정한다.
        // returned: 그 플레이어 손에 돌아갈 물건. 덜 닦은 접시, 다지지 못한 야채, 시작하지 못한 번과 고기다.
        // 클라이언트도 같은 물건을 스스로 손에 돌려놓으므로, 호스트는 이 값으로 기억을 맞춘다.
        public string Leave(int playerId, int sessionId, int partialValue, out ItemStack returned)
        {
            returned = ItemStack.Empty;
            if (!TryCloseSession(playerId, sessionId, out var session)) return null;

            switch (session.Station)
            {
                case StationId.Dish:
                    int cleaned = partialValue;
                    string violation = partialValue < 0 || partialValue > session.Plates
                        ? $"WASHED {partialValue} OF {session.Plates} PLATES"
                        : CheckElapsed(session, partialValue);
                    if (violation != null)
                    {
                        ResultRejected?.Invoke(playerId, session.Station, violation);
                        cleaned = 0;
                    }
                    returned = new ItemStack(CarryItem.DirtyPlate, session.Plates - cleaned);
                    return cleaned > 0 ? WashPlates(cleaned) : "LEFT THE SINK";
                case StationId.Prep:
                    returned = new ItemStack(CarryItem.Veggie, 1);
                    return "LEFT THE CUTTING BOARD";
                default:
                    // 번/패티는 중간에 나갈 수 없어, 나갔다면 미니게임을 열지 못한 것이다. 재료는 아직 손에 있다.
                    returned = new ItemStack(RequiredItem(session.Station), 1);
                    state.ReleaseClaim(session.Order, StepOf(session.Station));
                    return null;
            }
        }

        // 결과가 말이 되는지 본다. 문제가 없으면 null, 있으면 사유.
        private string CheckResult(Session session, int stars, int plates)
        {
            if (stars < 0 || stars > Order.MaxStepStars) return $"STARS {stars} OUT OF RANGE";
            return CheckElapsed(session, plates);
        }

        private string CheckElapsed(Session session, int plates)
        {
            double elapsed = clock() - session.OpenedAt;
            double min = limits.MinSecondsFor(session.Station, plates);
            return elapsed < min ? $"FINISHED IN {elapsed:0.00}s (MIN {min:0.00}s)" : null;
        }

        // 결과 없이 세션을 끝낸다. 주문 단계는 선점만 풀고, 설거지와 손질은 남는 것이 없다.
        private void Discard(Session session)
        {
            if (session.Order != null) state.ReleaseClaim(session.Order, StepOf(session.Station));
        }

        // 플레이어가 게임을 나갔다. 그 플레이어가 열어 둔 세션을 진행도 없이 모두 닫는다.
        // 주문 선점과 설거지통, 도마 점유가 풀려 남은 사람이 이어서 할 수 있다. 닫은 세션 수를 돌려준다.
        public int AbandonSessions(int playerId)
        {
            var owned = new List<int>();
            foreach (var pair in sessions)
                if (pair.Value.PlayerId == playerId) owned.Add(pair.Key);

            foreach (int sessionId in owned) Leave(playerId, sessionId, 0);
            return owned.Count;
        }

        // 닦은 접시를 싱크대 위에 올린다. E로 한 번에 집어 간다.
        private string WashPlates(int cleaned)
        {
            int n = Math.Max(0, Math.Min(cleaned, MaxPlatesPerWash));
            state.SetOutput(StationId.Dish, CarryItem.CleanPlate, n);
            return $"WASHED {n} PLATE(S)";
        }

        // 미니게임이 끝나면 조리대 위에 남는 결과물
        private static CarryItem ProductOf(StationId station)
        {
            switch (station)
            {
                case StationId.Bun: return CarryItem.CutBun;
                case StationId.Patty: return CarryItem.CookedPatty;
                case StationId.Prep: return CarryItem.ChoppedVeggie;
                case StationId.Stack: return CarryItem.Burger;
                default: return CarryItem.None;
            }
        }

        private static bool ProducesOutput(StationId station) => ProductOf(station) != CarryItem.None;

        private static string InUseReason(StationId station) =>
            station == StationId.Prep ? "CUTTING BOARD IN USE" : station.ToString().ToUpper() + " IN USE";

        private bool IsInUse(StationId station)
        {
            foreach (var session in sessions.Values)
                if (session.Station == station) return true;
            return false;
        }

        // 결과물 칸 자리를 조리대로 바꾼다. 결과물 칸이 아니면 false
        private static bool TryGetOutputStation(ItemSpot spot, out StationId station)
        {
            switch (spot)
            {
                case ItemSpot.BunOutput: station = StationId.Bun; return true;
                case ItemSpot.PattyOutput: station = StationId.Patty; return true;
                case ItemSpot.PrepOutput: station = StationId.Prep; return true;
                case ItemSpot.StackOutput: station = StationId.Stack; return true;
                case ItemSpot.DishOutput: station = StationId.Dish; return true;
                default: station = StationId.Order; return false;
            }
        }

        // E로 공용 자리를 쓴다. 들고 있으면 놓고, 빈손이면 집는다. 두 사람이 같은 칸을 동시에 집어도 먼저 온 요청만 받는다.
        // trail은 손에 든 물건이 거쳐 온 자리다. 놓으면 그 자리가 기억하고, 집으면 손에 이어 준다.
        public ItemOutcome UseSpot(ItemSpot spot, ItemStack held, ItemSpot[] trail)
        {
            if (state.IsClosed) return ItemOutcome.Reject(ClosedReason);
            ItemOutcome outcome = ApplySpot(spot, held);
            if (!outcome.Accepted) return outcome;

            if (outcome.Held.IsEmpty)
            {
                // 쌓기대에 놓은 재료는 쌓기에 쓰여 사라지므로 기억하지 않는다
                if (spot != ItemSpot.Tray) spotTrails[spot] = ItemTrail.Before(trail, spot);
                outcome.Trail = ItemTrail.Empty;
            }
            else
            {
                spotTrails.TryGetValue(spot, out ItemSpot[] stored);
                spotTrails.Remove(spot);
                outcome.Trail = ItemTrail.Then(stored, spot);
            }
            return outcome;
        }

        // 1개짜리 물건용 (테스트와 호출 편의)
        public ItemOutcome UseSpot(ItemSpot spot, CarryItem held) => UseSpot(spot, new ItemStack(held, 1), ItemTrail.Empty);
        public ItemOutcome UseSpot(ItemSpot spot, ItemStack held) => UseSpot(spot, held, ItemTrail.Empty);

        // Esc로 든 물건을 내려놓는다. 가장 최근에 집은 자리부터 되돌려 보고, 막혀 있으면 그 이전 자리로 보낸다.
        // 창고까지 가면 항상 돌아간다. 갈 곳이 하나도 없으면 손에 그대로 둔다.
        public ItemOutcome ReturnItem(ItemStack held, ItemSpot[] trail)
        {
            if (held.IsEmpty || trail == null) return ItemOutcome.Reject(CantPutBackReason);

            for (int i = trail.Length - 1; i >= 0; i--)
            {
                ItemSpot spot = trail[i];
                if (spot != ItemSpot.Storage)
                {
                    if (!TryPutBack(spot, held)) continue;
                    spotTrails[spot] = ItemTrail.Before(ItemTrail.Take(trail, i), spot);
                }
                return new ItemOutcome { Accepted = true, Held = ItemStack.Empty, Trail = ItemTrail.Empty };
            }
            return ItemOutcome.Reject(CantPutBackReason);
        }

        // 원래 자리에 되돌린다. 결과물 칸처럼 평소에는 집기만 하는 자리도 받는다.
        private bool TryPutBack(ItemSpot spot, ItemStack held)
        {
            switch (spot)
            {
                case ItemSpot.PlateReturn:
                    if (held.Item != CarryItem.DirtyPlate) return false;
                    state.ReturnDirtyPlates(held.Count);
                    return true;
                case ItemSpot.CleanPlatePass:
                    return held.Item == CarryItem.CleanPlate && state.TryPlaceOnPlatePass(held.Item, held.Count);
                case ItemSpot.DirtyPlatePass:
                    return held.Item == CarryItem.DirtyPlate && state.TryPlaceOnPlatePass(held.Item, held.Count);
            }

            // 미니게임이 진행 중인 조리대에 되돌리면 끝날 때 결과물과 부딪힌다
            if (TryGetOutputStation(spot, out StationId station))
                return !IsInUse(station) && state.TryReturnOutput(station, held);

            int slot = spot - ItemSpot.Pass0;
            if (slot < 0 || CarryItemNames.IsStackable(held.Item)) return false;
            return state.TryPlaceOnPass(slot, held.Item, held.Count);
        }

        private ItemOutcome ApplySpot(ItemSpot spot, ItemStack held)
        {
            if (spot == ItemSpot.Tray) return PlaceOnTray(held);
            if (spot == ItemSpot.PlateReturn) return UsePlateReturn(held);
            if (spot == ItemSpot.CleanPlatePass) return UsePlatePass(CarryItem.CleanPlate, held);
            if (spot == ItemSpot.DirtyPlatePass) return UsePlatePass(CarryItem.DirtyPlate, held);
            if (TryGetOutputStation(spot, out StationId outputStation)) return TakeOutput(outputStation, held);

            int slot = spot - ItemSpot.Pass0;
            if (!held.IsEmpty)
            {
                // 접시는 재료 전달대가 아니라 접시 전달대에 놓는다
                if (CarryItemNames.IsStackable(held.Item)) return ItemOutcome.Reject(PlatesGoOnPlatePassReason);
                return state.TryPlaceOnPass(slot, held.Item, held.Count)
                    ? Accept(ItemStack.Empty)
                    : ItemOutcome.Reject("PASS IS FULL");
            }

            return state.TryTakeFromPass(slot, out ItemStack taken) ? Accept(taken) : ItemOutcome.Reject("NOTHING HERE");
        }

        private static ItemOutcome Accept(ItemStack held) => new ItemOutcome { Accepted = true, Held = held };

        // 조리대 위 결과물은 빈손으로 전부 집기만 한다.
        private ItemOutcome TakeOutput(StationId station, ItemStack held)
        {
            if (!held.IsEmpty) return ItemOutcome.Reject("HANDS FULL");
            return state.TryTakeOutput(station, out ItemStack taken) ? Accept(taken) : ItemOutcome.Reject("NOTHING HERE");
        }

        // 접시 전달대: 그 종류 접시를 들고 있으면 전부 놓고, 빈손이면 전부 집는다.
        private ItemOutcome UsePlatePass(CarryItem plate, ItemStack held)
        {
            if (held.Item == plate)
            {
                state.TryPlaceOnPlatePass(plate, held.Count);
                return Accept(ItemStack.Empty);
            }
            if (!held.IsEmpty) return ItemOutcome.Reject($"ONLY {CarryItemNames.Of(plate)} HERE");

            return state.TryTakeFromPlatePass(plate, out int count)
                ? Accept(new ItemStack(plate, count))
                : ItemOutcome.Reject("NOTHING HERE");
        }

        // 반환구: 빈손이면 더러운 접시를 전부 집고, 더러운 접시를 들고 있으면 되돌린다.
        private ItemOutcome UsePlateReturn(ItemStack held)
        {
            if (held.Item == CarryItem.DirtyPlate)
            {
                state.ReturnDirtyPlates(held.Count);
                return Accept(ItemStack.Empty);
            }
            if (!held.IsEmpty) return ItemOutcome.Reject("HANDS FULL");

            return state.TryTakeDirtyPlates(out int count)
                ? Accept(new ItemStack(CarryItem.DirtyPlate, count))
                : ItemOutcome.Reject("NO DIRTY PLATES");
        }

        // 쌓기대는 놓기만 한다. 재료는 1개씩, 깨끗한 접시는 들고 온 만큼 전부 놓는다. 놓은 것은 쌓기에만 쓴다.
        private ItemOutcome PlaceOnTray(ItemStack held)
        {
            if (held.Item == CarryItem.CleanPlate)
            {
                state.AddCleanPlates(held.Count);
                return Accept(ItemStack.Empty);
            }
            if (!KitchenState.IsTrayItem(held.Item)) return ItemOutcome.Reject(TrayTakesReason);
            if (!state.TryPlaceOnTray(held.Item)) return ItemOutcome.Reject("ALREADY ON THE TRAY");
            return Accept(ItemStack.Empty);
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
                    return InteractOutcome.Reject(NoCleanPlateReason);
                case ClaimResult.TrayNotFull:
                    return InteractOutcome.Reject(NeedTrayReason);
                default:
                    return InteractOutcome.Reject("NO ORDER WAITING");
            }
        }

        // 설거지와 손질은 주문 선점이 없어, 둘이 같은 접시와 인분을 중복으로 처리하지 않게 한 번에 한 명만 받는다.
        private InteractOutcome OpenExclusive(int playerId, StationId station, int amount, string inUseReason)
        {
            foreach (var session in sessions.Values)
                if (session.Station == station) return InteractOutcome.Reject(inUseReason);

            int plates = station == StationId.Dish ? amount : 0;
            return new InteractOutcome
            {
                Accepted = true,
                SessionId = OpenSession(playerId, station, null, plates),
                Amount = amount,
            };
        }

        private int OpenSession(int playerId, StationId station, Order order, int plates = 0)
        {
            int id = nextSessionId++;
            sessions[id] = new Session
            {
                PlayerId = playerId,
                Station = station,
                Order = order,
                Plates = plates,
                OpenedAt = clock(),
            };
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
