using System;
using System.Collections.Generic;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;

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
        public int Seed;           // 패티: 성공 구간을 정하는 시드. 호스트가 정해 재현 검증에 같은 값을 쓴다
        public bool HasServe;
        public ServeResult Serve;

        public static InteractOutcome Reject(string reason) => new InteractOutcome { Reason = reason };
    }

    // 검증을 거친 결과 처리. Text는 그 플레이어에게 보여줄 문구(없으면 null),
    // Detail은 호스트 로그에 남길 판정 내용이다(검증하지 않았으면 null).
    public struct CompletionReport
    {
        public string Text;
        public bool Verified;
        public VerifyResult Check;
        public string Detail;

        public bool IsFlagged => Verified && Check.Verdict != VerifyVerdict.Accepted;

        // 양쪽 화면에 띄울 알림. 결과를 그대로 받았으면 null이다.
        public AlertKind? Alert => Verified ? AlertOf(Check.Fault) : null;

        private static AlertKind? AlertOf(VerifyFault fault)
        {
            switch (fault)
            {
                case VerifyFault.Timing:
                case VerifyFault.BrokenLog:
                    return AlertKind.MiniGameError;
                case VerifyFault.Tampered:
                    return AlertKind.AbnormalAccess;
                default:
                    return null;
            }
        }

        public static CompletionReport Plain(string text) => new CompletionReport { Text = text };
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
        public const int MaxPlatesPerWash = 64;   // 클라이언트가 보낸 닦은 접시 수의 상한
        public const string ClosedReason = "KITCHEN CLOSED";
        // 미니게임 중에는 손을 바꾸지 않는다. 나가면 들고 온 재료를 빈손에 돌려줘야 하기 때문이다.
        public const string BusyReason = "FINISH THE MINI-GAME FIRST";
        public const string NotInStorageReason = "NOT IN STORAGE";
        private const string HandsFullReason = "HANDS FULL";

        private class Session
        {
            public int PlayerId;
            public StationId Station;
            public Order Order;
            public double StartedAt;   // 결과 검증의 시간 창 계산에 쓴다
            public int Seed;
            public int Amount;
            // 미니게임을 열며 손에서 가져간 재료와 그 자취. 도중에 나가면 손에 돌려준다
            public ItemStack Held;
            public ItemSpot[] Trail;
        }

        private readonly KitchenState state;
        private readonly int minPattyStars;
        private readonly Dictionary<int, Session> sessions = new Dictionary<int, Session>();
        // 공용 자리에 놓인 물건이 그 전에 거쳐 온 자리. 집은 사람의 손으로 이어 준다. 호스트만 알면 된다.
        private readonly Dictionary<ItemSpot, ItemSpot[]> spotTrails = new Dictionary<ItemSpot, ItemSpot[]>();
        private int nextSessionId = 1;
        private readonly Random seedRandom = new Random();
        // 창고에서 꺼낼 수 있는 물건. 씬의 창고 칸이 정한다
        private readonly HashSet<CarryItem> storageItems = new HashSet<CarryItem>();
        // 비호스트 결과 검증. 꺼져 있으면(null) CompleteVerified도 주장한 값을 그대로 쓴다.
        private MiniGameVerifierSet verifiers;
        private Func<double> clock;

        // minPattyStars: 이 별 수보다 적게 구운 패티는 버려지고 주문은 다시 패티를 기다린다
        public KitchenRules(KitchenState state, int minPattyStars = 2)
        {
            this.state = state;
            this.minPattyStars = minPattyStars;
        }

        // 비호스트 결과를 입력 기록으로 다시 계산해 판정한다. hostClock은 초 단위 호스트 시계다.
        public void EnableVerification(MiniGameVerifierSet verifierSet, Func<double> hostClock)
        {
            verifiers = verifierSet;
            clock = hostClock;
        }

        private double Now => clock != null ? clock() : 0.0;

        // 창고에서 꺼낼 수 있는 물건을 정한다. 호스트가 판을 시작할 때 씬의 창고 칸으로 채운다.
        public void SetStorageItems(IEnumerable<CarryItem> items)
        {
            storageItems.Clear();
            if (items == null) return;
            foreach (var item in items)
                if (item != CarryItem.None) storageItems.Add(item);
        }

        // 그 장소를 쓰려면 손에 들고 있어야 하는 물건이 없을 때의 이유. 문구는 클라이언트 프롬프트와 같다.
        public static string HandReason(StationId station, CarryItem held)
        {
            switch (station)
            {
                case StationId.Bun:
                    return held == CarryItem.Bun ? null : "NEED A BUN - PRESS E AT BUN STORAGE";
                case StationId.Patty:
                    return held == CarryItem.Meat ? null : "NEED MEAT - TAKE IT FROM THE PASS";
                case StationId.Prep:
                    return held == CarryItem.Veggie ? null : "NEED VEGGIES - PRESS E AT VEGGIE STORAGE";
                case StationId.Dish:
                    return held == CarryItem.DirtyPlate ? null : "NEED DIRTY PLATES - TAKE THEM FROM THE RETURN";
                case StationId.Serve:
                    return held == CarryItem.Burger ? null : "NEED A BURGER - TAKE IT FROM THE STACK";
                default:
                    return null;
            }
        }

        // 그 플레이어가 미니게임 세션을 열어 두었는지
        public bool HasSession(int playerId)
        {
            foreach (var session in sessions.Values)
                if (session.PlayerId == playerId) return true;
            return false;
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

        public InteractOutcome Interact(int playerId, StationId station)
        {
            if (state.IsClosed) return InteractOutcome.Reject(ClosedReason);
            if (HasSession(playerId)) return InteractOutcome.Reject(BusyReason);
            string reason = UnavailableReason(state, station) ?? HandReason(station, state.HeldOf(playerId).Item);
            if (reason != null) return InteractOutcome.Reject(reason);

            // 결과물 칸이 조리대마다 하나라, 결과물이 나오는 조리대는 한 번에 한 명만 쓴다
            if (ProducesOutput(station) && IsInUse(station)) return InteractOutcome.Reject(InUseReason(station));

            switch (station)
            {
                case StationId.Serve: return Serve(playerId);
                case StationId.Bun: return ClaimStep(playerId, station, OrderStep.Bun);
                case StationId.Patty: return ClaimStep(playerId, station, OrderStep.Patty);
                case StationId.Stack: return ClaimStep(playerId, station, OrderStep.Stack);
                // 닦을 접시 수는 손에 든 더러운 접시 수다 (한 번에 닦는 상한까지)
                case StationId.Dish:
                    int plates = Math.Min(state.HeldOf(playerId).Count, MaxPlatesPerWash);
                    return OpenExclusive(playerId, station, plates, "SINK IN USE");
                // 손질은 들고 온 야채 하나로 1인분만 다진다
                case StationId.Prep: return OpenExclusive(playerId, station, PrepServingsPerChop, InUseReason(station));
                default: return InteractOutcome.Reject("UNKNOWN STATION");
            }
        }

        // 미니게임을 끝까지 했다. 세션 주인이 아니면 무시한다. 돌려주는 문구는 그 플레이어에게 보여줄 내용이다.
        // 호스트 자신과 혼자 하기가 쓴다. 비호스트의 결과는 CompleteVerified로 받는다.
        public string Complete(int playerId, int sessionId, int stars, int value)
        {
            // 판이 끝난 뒤 도착한 결과는 반영하지 않는다 (결과창 숫자가 바뀌지 않게)
            if (state.IsClosed) return null;
            if (!TryCloseSession(playerId, sessionId, out var session)) return null;
            return Apply(session, stars, value);
        }

        // 비호스트의 결과: 입력 기록을 같은 Logic으로 다시 계산한다. 주장과 다르면 호스트 값으로 교정하고,
        // 불가능한 기록이면 결과를 버리고 선점을 풀어 다른 사람이 이어서 할 수 있게 한다.
        public CompletionReport CompleteVerified(int playerId, int sessionId, int stars, int value, MiniGameLog log)
        {
            if (verifiers == null) return CompletionReport.Plain(Complete(playerId, sessionId, stars, value));
            if (state.IsClosed) return default;
            if (!TryCloseSession(playerId, sessionId, out var session)) return default;

            VerifyResult check = verifiers.Verify(MiniGameOf(session.Station), log, ContextOf(session, stars, value));
            // 거부된 재료는 돌려주지 않는다 (설거지는 닦지 못한 접시가 그대로 남아 있으므로 돌려준다)
            string text = check.IsApplied ? Apply(session, check.Stars, check.Value) : Release(session, 0, returnIngredient: false);
            return Report(session, sessionId, stars, value, check, text);
        }

        // 도중에 나갔다. 설거지는 마친 만큼 반영하고, 주문 단계는 선점을 되돌린다. 손질은 다 다져야 인정한다.
        public string Leave(int playerId, int sessionId, int partialValue)
        {
            if (!TryCloseSession(playerId, sessionId, out var session)) return null;
            return Release(session, partialValue);
        }

        // 비호스트가 도중에 나갔다. 마친 만큼을 인정하는 설거지만 기록을 다시 계산한다.
        public CompletionReport LeaveVerified(int playerId, int sessionId, int partialValue, MiniGameLog log)
        {
            if (verifiers == null) return CompletionReport.Plain(Leave(playerId, sessionId, partialValue));
            if (!TryCloseSession(playerId, sessionId, out var session)) return default;
            // 아무것도 닦지 않았다고 하면 확인할 것이 없다 (Esc를 바로 누른 경우)
            if (session.Station != StationId.Dish || partialValue <= 0) return CompletionReport.Plain(Release(session, 0));

            VerifyResult check = verifiers.Verify(MiniGameType.Dish, log, ContextOf(session, 0, partialValue));
            string text = Release(session, check.IsApplied ? check.Value : 0);
            return Report(session, sessionId, 0, partialValue, check, text);
        }

        private VerifyContext ContextOf(Session session, int claimedStars, int claimedValue) => new VerifyContext
        {
            Recipe = session.Order?.Recipe,
            PattyRounds = session.Order != null ? PattyDonenessInfo.Rounds(session.Order.Info.Doneness) : 0,
            Seed = session.Seed,
            Amount = session.Amount,
            Elapsed = Now - session.StartedAt,
            ClaimedStars = claimedStars,
            ClaimedValue = claimedValue,
        };

        // 교정과 거부는 그 플레이어 화면에 바로 보이도록 문구 앞에 붙인다.
        private static CompletionReport Report(Session session, int sessionId, int stars, int value, VerifyResult check, string text)
        {
            switch (check.Verdict)
            {
                case VerifyVerdict.Corrected:
                    text = text != null ? "RESULT CORRECTED - " + text : "RESULT CORRECTED";
                    break;
                case VerifyVerdict.Rejected:
                    text = "RESULT REJECTED - " + check.Reason;
                    break;
            }
            return new CompletionReport
            {
                Text = text,
                Verified = true,
                Check = check,
                Detail = $"{session.Station} session {sessionId} player {session.PlayerId}: {check.Verdict} " +
                         $"claimed {stars}/{value} host {check.Stars}/{check.Value} " +
                         $"play {check.PlaySeconds:0.00}s elapsed {check.Elapsed:0.00}s overhead {check.Elapsed - check.PlaySeconds:0.00}s" +
                         (check.Reason != null ? $" ({check.Reason})" : ""),
            };
        }

        // 세션의 결과를 주방 상태에 반영한다.
        private string Apply(Session session, int stars, int value)
        {
            switch (session.Station)
            {
                case StationId.Dish:
                    return WashPlates(session, value);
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

        // 결과 없이 세션을 닫는다. 설거지는 마친 만큼 반영하고, 주문 단계는 선점을 되돌린다.
        // returnIngredient: 미니게임을 열며 가져간 재료(번, 고기, 야채)를 손에 돌려줄지. 결과가 거부되면 돌려주지 않는다.
        private string Release(Session session, int partialValue, bool returnIngredient = true)
        {
            switch (session.Station)
            {
                case StationId.Dish:
                    return partialValue > 0 ? WashPlates(session, partialValue) : ReturnUnwashed(session, 0);
                case StationId.Prep:
                    if (returnIngredient) GiveBack(session);
                    return "LEFT THE CUTTING BOARD";
                default:
                    state.ReleaseClaim(session.Order, StepOf(session.Station));
                    if (returnIngredient) GiveBack(session);
                    return null;
            }
        }

        // 세션이 가져간 재료를 그 플레이어의 손에 돌려준다.
        private void GiveBack(Session session) => GiveBack(session.PlayerId, session.Held, session.Trail);

        // 손이 비어 있으면 그대로 쥐여 주고, 같은 접시를 들고 있으면 합친다.
        // 세션 중에는 손 변경을 막으므로 다른 물건과 부딪히는 일은 없다.
        private void GiveBack(int playerId, ItemStack stack, ItemSpot[] trail)
        {
            if (stack.IsEmpty) return;
            ItemStack current = state.HeldOf(playerId);
            if (current.IsEmpty) state.SetHeld(playerId, stack, trail);
            else if (current.Item == stack.Item && CarryItemNames.IsStackable(stack.Item))
                state.SetHeld(playerId, new ItemStack(stack.Item, current.Count + stack.Count), state.TrailOf(playerId));
        }

        private static MiniGameType MiniGameOf(StationId station)
        {
            switch (station)
            {
                case StationId.Bun: return MiniGameType.Bun;
                case StationId.Patty: return MiniGameType.Patty;
                case StationId.Stack: return MiniGameType.Stack;
                case StationId.Dish: return MiniGameType.Dish;
                case StationId.Prep: return MiniGameType.Prep;
                default: return MiniGameType.None;
            }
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

        // 닦은 접시를 싱크대 위에 올린다. E로 한 번에 집어 간다. 들고 온 접시 수보다 많이 닦을 수는 없다.
        private string WashPlates(Session session, int cleaned)
        {
            int n = Math.Max(0, Math.Min(cleaned, session.Amount));
            state.SetOutput(StationId.Dish, CarryItem.CleanPlate, n);
            ReturnUnwashed(session, n);
            return $"WASHED {n} PLATE(S)";
        }

        // 닦지 못한 더러운 접시는 손에 돌려준다.
        private string ReturnUnwashed(Session session, int cleaned)
        {
            int left = session.Amount - cleaned;
            if (left > 0) GiveBack(session.PlayerId, new ItemStack(CarryItem.DirtyPlate, left), session.Trail);
            return cleaned > 0 ? null : "LEFT THE SINK";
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

        // 손을 바꾸는 요청을 받을 수 없는 이유. 받을 수 있으면 null
        private string HandLockedReason(int playerId)
        {
            if (state.IsClosed) return ClosedReason;
            return HasSession(playerId) ? BusyReason : null;
        }

        // E로 공용 자리를 쓴다. 들고 있으면 놓고, 빈손이면 집는다. 두 사람이 같은 칸을 동시에 집어도 먼저 온 요청만 받는다.
        // 손의 물건과 자취는 요청이 아니라 상태에서 읽는다. 수락되면 그 플레이어의 손을 바꾼다.
        public ItemOutcome UseSpot(int playerId, ItemSpot spot)
        {
            string locked = HandLockedReason(playerId);
            if (locked != null) return ItemOutcome.Reject(locked);

            ItemOutcome outcome = UseSpot(spot, state.HeldOf(playerId), state.TrailOf(playerId));
            if (outcome.Accepted) state.SetHeld(playerId, outcome.Held, outcome.Trail);
            return outcome;
        }

        // trail은 손에 든 물건이 거쳐 온 자리다. 놓으면 그 자리가 기억하고, 집으면 손에 이어 준다.
        private ItemOutcome UseSpot(ItemSpot spot, ItemStack held, ItemSpot[] trail)
        {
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

        // 창고 칸을 쓴다. 빈손이면 1개를 꺼내고, 그 물건 1개를 들고 있으면 도로 넣는다. 창고 재고는 무한이다.
        public ItemOutcome UseStorage(int playerId, CarryItem item)
        {
            string locked = HandLockedReason(playerId);
            if (locked != null) return ItemOutcome.Reject(locked);
            if (!storageItems.Contains(item)) return ItemOutcome.Reject(NotInStorageReason);

            ItemStack held = state.HeldOf(playerId);
            ItemOutcome outcome;
            if (held.IsEmpty) outcome = new ItemOutcome { Accepted = true, Held = new ItemStack(item, 1), Trail = StorageTrail };
            else if (held.Item == item && held.Count == 1) outcome = Accept(ItemStack.Empty);
            else return ItemOutcome.Reject(HandsFullReason);

            state.SetHeld(playerId, outcome.Held, outcome.Trail);
            return outcome;
        }

        // 창고에서 꺼낸 물건은 Esc로 내려놓으면 창고로 돌아간다
        private static readonly ItemSpot[] StorageTrail = { ItemSpot.Storage };

        // Esc로 든 물건을 내려놓는다. 가장 최근에 집은 자리부터 되돌려 보고, 막혀 있으면 그 이전 자리로 보낸다.
        // 창고까지 가면 항상 돌아간다. 갈 곳이 하나도 없으면 손에 그대로 둔다. 거쳐 온 자리가 없으면 손만 비운다.
        public ItemOutcome ReturnItem(int playerId)
        {
            // 영업이 끝난 뒤의 내려놓기는 지금처럼 막지 않는다 (주방 수치를 바꾸지 않는다)
            if (HasSession(playerId)) return ItemOutcome.Reject(BusyReason);

            ItemOutcome outcome = ReturnItem(state.HeldOf(playerId), state.TrailOf(playerId));
            if (outcome.Accepted) state.SetHeld(playerId, ItemStack.Empty, null);
            return outcome;
        }

        private ItemOutcome ReturnItem(ItemStack held, ItemSpot[] trail)
        {
            if (held.IsEmpty) return ItemOutcome.Reject(CantPutBackReason);
            if (trail == null || trail.Length == 0) return Accept(ItemStack.Empty);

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

        // 들고 온 버거를 내보낸다. 손은 비운다.
        private InteractOutcome Serve(int playerId)
        {
            if (!state.TryServe(out ServeResult result)) return InteractOutcome.Reject("NOTHING READY TO SERVE");
            state.SetHeld(playerId, ItemStack.Empty, null);
            return new InteractOutcome { Accepted = true, OrderId = result.OrderId, HasServe = true, Serve = result };
        }

        private InteractOutcome ClaimStep(int playerId, StationId station, OrderStep step)
        {
            switch (state.TryClaim(step, out Order order))
            {
                case ClaimResult.Ok:
                    // 패티 성공 구간은 시드로 정해진다. 호스트가 정해야 결과를 같은 구간으로 재현할 수 있다
                    int seed = station == StationId.Patty ? seedRandom.Next(1, int.MaxValue) : 0;
                    int id = OpenSession(playerId, station, order, 0, seed);
                    return new InteractOutcome { Accepted = true, SessionId = id, OrderId = order.Id, Seed = seed };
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

            return new InteractOutcome
            {
                Accepted = true,
                SessionId = OpenSession(playerId, station, null, amount),
                Amount = amount,
            };
        }

        private int OpenSession(int playerId, StationId station, Order order, int amount, int seed = 0)
        {
            int id = nextSessionId++;
            var session = new Session
            {
                PlayerId = playerId, Station = station, Order = order, StartedAt = Now, Seed = seed, Amount = amount,
            };
            TakeIngredient(session);
            sessions[id] = session;
            return id;
        }

        // 미니게임을 열며 손의 재료를 쓴다. 설거지는 닦을 접시 수만큼만 가져가고 나머지는 손에 남는다.
        // 쌓기는 쌓기대의 재료를 쓰므로 손을 건드리지 않는다.
        private void TakeIngredient(Session session)
        {
            if (HandReason(session.Station, CarryItem.None) == null) return;   // 손 조건이 없는 장소

            ItemStack held = state.HeldOf(session.PlayerId);
            ItemSpot[] trail = state.TrailOf(session.PlayerId);
            int taken = session.Station == StationId.Dish ? session.Amount : held.Count;
            session.Held = new ItemStack(held.Item, taken);
            session.Trail = trail;
            state.SetHeld(session.PlayerId, new ItemStack(held.Item, held.Count - taken), trail);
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
