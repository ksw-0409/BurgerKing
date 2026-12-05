using System;
using System.Collections.Generic;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;

namespace BurgerCoop.Core
{
    public enum ClaimResult
    {
        Ok = 0,
        NoOrderWaiting = 1,   // 그 단계를 기다리는 주문이 없다
        NoCleanPlate = 2,     // 쌓을 주문은 있는데 깨끗한 접시가 없다
        TrayNotFull = 3,      // 쌓을 주문은 있는데 쌓기대에 번, 야채, 패티가 다 놓이지 않았다
    }

    public readonly struct ServeResult
    {
        public readonly int OrderId;
        public readonly int TotalStars;
        public readonly BurgerGrade Grade;
        public readonly int Payout;
        public readonly string Name;
        public readonly int MenuIndex;   // KitchenSettings.menu 번호. 판 결과를 네트워크로 보낼 때 이름 대신 이 번호만 보낸다

        public ServeResult(int orderId, int totalStars, BurgerGrade grade, int payout,
            string name, int menuIndex = RecipeInfo.NoMenuIndex)
        {
            OrderId = orderId;
            TotalStars = totalStars;
            Grade = grade;
            Payout = payout;
            Name = name;
            MenuIndex = menuIndex;
        }
    }

    // 주방의 모든 게임 상태. 유니티 의존이 없고, 상태 변경은 전부 이 클래스의 명령(메서드)으로만 한다.
    // 나중에 서버가 이 클래스를 그대로 들고 명령을 검증·실행하게 만들 수 있다.
    public class KitchenState
    {
        // 쌓기대에 놓을 수 있는 재료. 쌓기 한 번에 하나씩 다 쓴다. 스냅샷의 Tray 배열이 이 순서를 따른다.
        public static readonly CarryItem[] TrayItems = { CarryItem.CutBun, CarryItem.ChoppedVeggie, CarryItem.CookedPatty };

        private readonly List<Order> orders = new List<Order>();
        private readonly List<ServeResult> servedLog = new List<ServeResult>();   // 이번 판에 서빙한 버거 (결과창용)
        private readonly ItemStack[] passSlots;
        private readonly bool[] tray = new bool[TrayItems.Length];
        // 미니게임이 끝나고 조리대 위에 떠 있는 결과물. StationId 번호로 찾는다.
        private readonly ItemStack[] outputs = new ItemStack[OutputSlotCount];

        private const int OutputSlotCount = (int)StationId.Serve + 1;

        // 2인 협동. 플레이어 번호는 호스트(혼자 하기 포함) 0, 클라이언트 1이다.
        public const int PlayerCount = 2;
        // 플레이어 손의 물건과 그 물건이 거쳐 온 자리. 두 화면이 같은 손을 보도록 호스트가 원본을 갖고 스냅샷으로 보낸다.
        private readonly ItemStack[] hands = new ItemStack[PlayerCount];
        private readonly ItemSpot[][] trails = { ItemTrail.Empty, ItemTrail.Empty };

        private readonly int maxActiveOrders;
        private readonly PricingRules pricing;
        private int nextOrderId = 1;

        public int Money { get; private set; }
        public int CleanPlates { get; private set; }   // 쌓기대에 놓인 깨끗한 접시
        public int DirtyPlates { get; private set; }   // 반환구에 쌓인 더러운 접시
        public int CleanPlatesOnPass { get; private set; }   // 중앙 깨끗한 접시 전달대에 놓인 접시
        public int DirtyPlatesOnPass { get; private set; }   // 중앙 더러운 접시 전달대에 놓인 접시
        public int ServedCount { get; private set; }
        public IReadOnlyList<ServeResult> ServedLog => servedLog;
        // 판이 끝났다. 새 주문과 서빙을 받지 않는다 (규칙도 상호작용을 거절한다).
        public bool IsClosed { get; private set; }
        public IReadOnlyList<Order> Orders => orders;
        public int MaxActiveOrders => maxActiveOrders;
        public bool HasOrderRoom => orders.Count < maxActiveOrders;

        public event Action Changed;
        public event Action<ServeResult> Served;

        public int PassSlotCount => passSlots.Length;
        public bool TrayFull => Array.TrueForAll(tray, has => has);

        public KitchenState(int startCleanPlates, PricingRules pricing, int passSlotCount = 2, int maxActiveOrders = 4)
        {
            this.maxActiveOrders = Math.Max(maxActiveOrders, 1);
            CleanPlates = Math.Max(startCleanPlates, 0);
            passSlots = new ItemStack[Math.Max(passSlotCount, 1)];
            this.pricing = pricing ?? PricingRules.Default;
        }

        public PricingRules Pricing => pricing;

        // 영업 종료. 이후 늦게 도착한 요청이 결과를 바꾸지 못하게 한다.
        public void Close()
        {
            if (IsClosed) return;
            IsClosed = true;
            Changed?.Invoke();
        }

        // 1) 손님 주문: 진행 중 주문이 한도보다 적으면 바로 주문을 만든다. 한도가 차 있으면 받지 않는다.
        public bool TryAddOrder(RecipeInfo recipe, out Order order)
        {
            order = null;
            if (IsClosed || recipe == null || recipe.Ingredients.Count == 0 || !HasOrderRoom) return false;

            order = new Order(nextOrderId++, recipe);
            orders.Add(order);
            Changed?.Invoke();
            return true;
        }

        public bool AnyWaiting(OrderStep step)
        {
            foreach (var o in orders) if (o.CanStart(step)) return true;
            return false;
        }

        // 2~4) 그 단계를 기다리는 가장 오래된 주문을 선점한다. 쌓기는 깨끗한 접시 1장과 쌓기대 재료를 같이 가져간다.
        // 선점하면 다른 사람이 같은 주문의 같은 단계를 또 하지 못한다.
        public ClaimResult TryClaim(OrderStep step, out Order order)
        {
            order = null;
            foreach (var o in orders)
            {
                if (!o.CanStart(step)) continue;

                if (step == OrderStep.Stack)
                {
                    if (CleanPlates <= 0) return ClaimResult.NoCleanPlate;
                    if (!TrayFull) return ClaimResult.TrayNotFull;
                    CleanPlates--;
                    o.PlateReserved = true;
                    SetTray(false);
                    o.TrayReserved = true;
                }

                o.Claim(step);
                order = o;
                Changed?.Invoke();
                return ClaimResult.Ok;
            }
            return ClaimResult.NoOrderWaiting;
        }

        // 선점한 단계를 끝냈다. 별은 0~3으로 보정된다.
        public bool CompleteStep(Order order, OrderStep step, int stars)
        {
            if (order == null || !orders.Contains(order) || !order.IsClaimed(step)) return false;

            order.Complete(step, stars);
            Changed?.Invoke();
            return true;
        }

        // 선점을 취소한다 (쌓기였다면 확보했던 접시와 쌓기대 재료를 돌려준다).
        public bool ReleaseClaim(Order order, OrderStep step)
        {
            if (order == null || !orders.Contains(order) || !order.IsClaimed(step)) return false;

            order.Unclaim(step);
            if (step == OrderStep.Stack && order.PlateReserved)
            {
                order.PlateReserved = false;
                CleanPlates++;
            }
            if (step == OrderStep.Stack && order.TrayReserved)
            {
                order.TrayReserved = false;
                SetTray(true);
            }
            Changed?.Invoke();
            return true;
        }

        public bool AnyReadyToServe()
        {
            foreach (var o in orders) if (o.ReadyToServe) return true;
            return false;
        }

        // 6) 메뉴 나가기: 완성된 가장 오래된 주문을 내보내고 돈을 번다. 접시는 더러워져 돌아온다.
        public bool TryServe(out ServeResult result)
        {
            result = default;
            if (IsClosed) return false;
            for (int i = 0; i < orders.Count; i++)
            {
                var o = orders[i];
                if (!o.ReadyToServe) continue;

                int stars = o.TotalStars;
                int payout = pricing.PriceOf(stars);
                result = new ServeResult(o.Id, stars, pricing.GradeOf(stars), payout, o.Info.Name, o.Info.MenuIndex);

                orders.RemoveAt(i);
                Money += payout;
                DirtyPlates++;
                ServedCount++;
                servedLog.Add(result);
                Changed?.Invoke();
                Served?.Invoke(result);
                return true;
            }
            return false;
        }

        // 반환구의 더러운 접시를 전부 집는다.
        public bool TryTakeDirtyPlates(out int count)
        {
            count = DirtyPlates;
            if (count <= 0) return false;

            DirtyPlates = 0;
            Changed?.Invoke();
            return true;
        }

        // 들고 있던 더러운 접시를 반환구에 되돌린다.
        public void ReturnDirtyPlates(int count)
        {
            if (count <= 0) return;
            DirtyPlates += count;
            Changed?.Invoke();
        }

        // 깨끗한 접시를 쌓기대에 놓는다. 쌓기 한 번에 1장씩 쓴다.
        public void AddCleanPlates(int count)
        {
            if (count <= 0) return;
            CleanPlates += count;
            Changed?.Invoke();
        }

        // 중앙 접시 전달대에 놓인 접시 수. 깨끗한 접시와 더러운 접시는 칸이 따로 있다.
        public int PlatesOnPass(CarryItem plate) =>
            plate == CarryItem.CleanPlate ? CleanPlatesOnPass : plate == CarryItem.DirtyPlate ? DirtyPlatesOnPass : 0;

        // 접시 전달대에 들고 온 접시를 전부 놓는다. 같은 종류끼리 쌓인다.
        public bool TryPlaceOnPlatePass(CarryItem plate, int count)
        {
            if (count <= 0) return false;
            if (plate == CarryItem.CleanPlate) CleanPlatesOnPass += count;
            else if (plate == CarryItem.DirtyPlate) DirtyPlatesOnPass += count;
            else return false;

            Changed?.Invoke();
            return true;
        }

        // 접시 전달대의 접시를 전부 집는다.
        public bool TryTakeFromPlatePass(CarryItem plate, out int count)
        {
            count = PlatesOnPass(plate);
            if (count <= 0) return false;

            if (plate == CarryItem.CleanPlate) CleanPlatesOnPass = 0;
            else DirtyPlatesOnPass = 0;
            Changed?.Invoke();
            return true;
        }

        // 중앙 전달대 한 칸에 놓인 물건. 범위 밖이면 빈 칸
        public ItemStack PassStack(int slot) => IsPassSlot(slot) ? passSlots[slot] : ItemStack.Empty;
        public CarryItem PassItem(int slot) => PassStack(slot).Item;

        // 전달대에 물건을 놓는다. 빈 칸이면 그대로 놓고, 같은 접시가 놓여 있으면 합친다. 그 밖에는 칸마다 1개다.
        public bool TryPlaceOnPass(int slot, CarryItem item, int count = 1)
        {
            if (!IsPassSlot(slot) || item == CarryItem.None || count <= 0) return false;

            var current = passSlots[slot];
            if (current.IsEmpty) passSlots[slot] = new ItemStack(item, count);
            else if (current.Item == item && CarryItemNames.IsStackable(item)) passSlots[slot] = new ItemStack(item, current.Count + count);
            else return false;

            Changed?.Invoke();
            return true;
        }

        // 전달대 칸의 물건을 전부 집는다.
        public bool TryTakeFromPass(int slot, out ItemStack taken)
        {
            taken = PassStack(slot);
            if (taken.IsEmpty) return false;

            passSlots[slot] = ItemStack.Empty;
            Changed?.Invoke();
            return true;
        }

        // 조리대 위 결과물. 없으면 빈 칸
        public ItemStack OutputStack(StationId station) => IsOutputSlot(station) ? outputs[(int)station] : ItemStack.Empty;
        public CarryItem OutputOf(StationId station) => OutputStack(station).Item;

        // 미니게임 결과물을 조리대 위에 올린다. 같은 접시가 이미 있으면 더한다.
        // 규칙이 결과물이 남은 조리대를 못 쓰게 하므로 다른 물건과 겹칠 일은 없다.
        public void SetOutput(StationId station, CarryItem item, int count = 1)
        {
            if (!IsOutputSlot(station) || item == CarryItem.None || count <= 0) return;

            var current = outputs[(int)station];
            int total = current.Item == item ? current.Count + count : count;
            outputs[(int)station] = new ItemStack(item, total);
            Changed?.Invoke();
        }

        // 집어 갔던 결과물을 조리대 위에 되돌린다. 칸이 비었거나 같은 접시가 있을 때만 받는다.
        public bool TryReturnOutput(StationId station, ItemStack stack)
        {
            if (!IsOutputSlot(station) || stack.IsEmpty) return false;

            var current = outputs[(int)station];
            if (!current.IsEmpty && !(current.Item == stack.Item && CarryItemNames.IsStackable(stack.Item))) return false;

            outputs[(int)station] = new ItemStack(stack.Item, current.Count + stack.Count);
            Changed?.Invoke();
            return true;
        }

        // 조리대 위 결과물을 전부 집는다.
        public bool TryTakeOutput(StationId station, out ItemStack taken)
        {
            taken = OutputStack(station);
            if (taken.IsEmpty) return false;

            outputs[(int)station] = ItemStack.Empty;
            Changed?.Invoke();
            return true;
        }

        private static bool IsOutputSlot(StationId station) => (int)station < OutputSlotCount;

        public static bool IsTrayItem(CarryItem item) => Array.IndexOf(TrayItems, item) >= 0;

        public bool TrayHas(CarryItem item)
        {
            int index = Array.IndexOf(TrayItems, item);
            return index >= 0 && tray[index];
        }

        // 쌓기대에 재료를 놓는다. 재료마다 한 자리씩이라 같은 것을 두 번 놓을 수 없다.
        public bool TryPlaceOnTray(CarryItem item)
        {
            int index = Array.IndexOf(TrayItems, item);
            if (index < 0 || tray[index]) return false;

            tray[index] = true;
            Changed?.Invoke();
            return true;
        }

        private static bool IsPlayer(int playerId) => playerId >= 0 && playerId < PlayerCount;

        // 그 플레이어 손의 물건. 없는 번호면 빈손
        public ItemStack HeldOf(int playerId) => IsPlayer(playerId) ? hands[playerId] : ItemStack.Empty;
        public ItemSpot[] TrailOf(int playerId) => IsPlayer(playerId) ? trails[playerId] : ItemTrail.Empty;

        // 손의 물건을 바꾼다. 빈손이면 되돌릴 곳도 없으므로 자취를 비운다.
        public void SetHeld(int playerId, ItemStack stack, ItemSpot[] trail)
        {
            if (!IsPlayer(playerId)) return;
            ItemSpot[] next = stack.IsEmpty || trail == null ? ItemTrail.Empty : trail;
            var current = hands[playerId];
            if (current.Item == stack.Item && current.Count == stack.Count && SameTrail(trails[playerId], next)) return;

            hands[playerId] = stack;
            trails[playerId] = next;
            Changed?.Invoke();
        }

        private static bool SameTrail(ItemSpot[] a, ItemSpot[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private bool IsPassSlot(int slot) => slot >= 0 && slot < passSlots.Length;

        private void SetTray(bool has)
        {
            for (int i = 0; i < tray.Length; i++) tray[i] = has;
        }

        public Order FindOrder(int orderId)
        {
            foreach (var o in orders) if (o.Id == orderId) return o;
            return null;
        }

        public KitchenSnapshot CreateSnapshot()
        {
            var orderSnapshots = new OrderSnapshot[orders.Count];
            for (int i = 0; i < orders.Count; i++)
            {
                var o = orders[i];
                orderSnapshots[i] = new OrderSnapshot
                {
                    Id = o.Id,
                    MenuIndex = o.Info.MenuIndex,
                    Stars = o.CopyStars(),
                    Claimed = o.CopyClaimed(),
                    PlateReserved = o.PlateReserved,
                    TrayReserved = o.TrayReserved,
                };
            }

            return new KitchenSnapshot
            {
                Money = Money,
                CleanPlates = CleanPlates,
                DirtyPlates = DirtyPlates,
                CleanPlatesOnPass = CleanPlatesOnPass,
                DirtyPlatesOnPass = DirtyPlatesOnPass,
                ServedCount = ServedCount,
                PassSlots = (ItemStack[])passSlots.Clone(),
                Tray = (bool[])tray.Clone(),
                Outputs = (ItemStack[])outputs.Clone(),
                Orders = orderSnapshots,
                Hands = CreateHandSnapshots(),
            };
        }

        private HandSnapshot[] CreateHandSnapshots()
        {
            var result = new HandSnapshot[PlayerCount];
            for (int i = 0; i < PlayerCount; i++)
                result[i] = new HandSnapshot { Held = hands[i], Trail = (ItemSpot[])trails[i].Clone() };
            return result;
        }

        // 클라이언트의 복사본을 호스트 상태로 덮어쓴다. 열려 있는 화면이 쥐고 있을 수 있어 같은 주문은 객체를 유지한다.
        public void ApplySnapshot(KitchenSnapshot snapshot, Func<int, RecipeInfo> resolveRecipe)
        {
            Money = snapshot.Money;
            CleanPlates = snapshot.CleanPlates;
            DirtyPlates = snapshot.DirtyPlates;
            CleanPlatesOnPass = snapshot.CleanPlatesOnPass;
            DirtyPlatesOnPass = snapshot.DirtyPlatesOnPass;
            ServedCount = snapshot.ServedCount;
            // 칸 수는 접속 때 설정 해시로 같음을 확인했다. 그래도 어긋나면 겹치는 칸만 받는다.
            for (int i = 0; i < passSlots.Length; i++)
                passSlots[i] = i < snapshot.PassSlots.Length ? snapshot.PassSlots[i] : ItemStack.Empty;
            for (int i = 0; i < tray.Length; i++)
                tray[i] = i < snapshot.Tray.Length && snapshot.Tray[i];
            for (int i = 0; i < outputs.Length; i++)
                outputs[i] = i < snapshot.Outputs.Length ? snapshot.Outputs[i] : ItemStack.Empty;

            var next = new List<Order>(snapshot.Orders.Length);
            foreach (var s in snapshot.Orders)
            {
                Order order = FindOrder(s.Id) ?? new Order(s.Id, resolveRecipe(s.MenuIndex));
                order.Restore(s.Stars, s.Claimed, s.PlateReserved, s.TrayReserved);
                next.Add(order);
            }
            orders.Clear();
            orders.AddRange(next);

            // 손은 플레이어 수가 고정이다. 받지 못한 손은 빈손으로 둔다.
            for (int i = 0; i < PlayerCount; i++)
            {
                HandSnapshot hand = snapshot.Hands != null && i < snapshot.Hands.Length ? snapshot.Hands[i] : null;
                hands[i] = hand != null ? hand.Held : ItemStack.Empty;
                trails[i] = hand?.Trail == null || hands[i].IsEmpty ? ItemTrail.Empty : hand.Trail;
            }

            Changed?.Invoke();
        }
    }
}
