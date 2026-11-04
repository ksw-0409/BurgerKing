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
        NoPrep = 3,           // 쌓을 주문은 있는데 다진 채소가 없다
    }

    public readonly struct ServeResult
    {
        public readonly int OrderId;
        public readonly int TotalStars;
        public readonly BurgerGrade Grade;
        public readonly int Payout;
        public readonly string Name;

        public ServeResult(int orderId, int totalStars, BurgerGrade grade, int payout,
            string name)
        {
            OrderId = orderId;
            TotalStars = totalStars;
            Grade = grade;
            Payout = payout;
            Name = name;
        }
    }

    // 주방의 모든 게임 상태. 유니티 의존이 없고, 상태 변경은 전부 이 클래스의 명령(메서드)으로만 한다.
    // 나중에 서버가 이 클래스를 그대로 들고 명령을 검증·실행하게 만들 수 있다.
    public class KitchenState
    {
        private readonly List<Order> orders = new List<Order>();
        private readonly Queue<RecipeInfo> tickets = new Queue<RecipeInfo>();
        private readonly int maxPendingTickets;
        private readonly int maxActiveOrders;
        private readonly PricingRules pricing;
        private int nextOrderId = 1;

        public int Money { get; private set; }
        public int CleanPlates { get; private set; }
        public int DirtyPlates { get; private set; }
        public int PrepServings { get; private set; }
        public int MaxPrepServings { get; }
        public int PrepMissing => MaxPrepServings - PrepServings;
        public int PendingTickets => tickets.Count;
        public int ServedCount { get; private set; }
        public IReadOnlyList<Order> Orders => orders;
        public bool HasOrderRoom => orders.Count < maxActiveOrders;

        public event Action Changed;
        public event Action<ServeResult> Served;

        public KitchenState(int startCleanPlates, int maxPendingTickets, PricingRules pricing,
                            int maxPrepServings = 4, int startPrepServings = 4, int maxActiveOrders = 32)
        {
            this.maxActiveOrders = Math.Max(maxActiveOrders, 1);
            CleanPlates = Math.Max(startCleanPlates, 0);
            MaxPrepServings = Math.Max(maxPrepServings, 1);
            PrepServings = Math.Max(0, Math.Min(startPrepServings, MaxPrepServings));
            this.maxPendingTickets = Math.Max(maxPendingTickets, 0);
            this.pricing = pricing ?? PricingRules.Default;
        }

        public PricingRules Pricing => pricing;

        // 손님이 주문서를 냈다. 대기 한도가 차 있으면 받지 않는다.
        public bool AddTicket(RecipeInfo recipe)
        {
            if (recipe == null || recipe.Ingredients.Count == 0 || tickets.Count >= maxPendingTickets) return false;

            tickets.Enqueue(recipe);
            Changed?.Invoke();
            return true;
        }

        // 1) 주문서 받기: 가장 오래 기다린 주문서로 주문을 만든다.
        public bool TryTakeTicket(out Order order)
        {
            order = null;
            if (tickets.Count == 0 || !HasOrderRoom) return false;

            order = new Order(nextOrderId++, tickets.Dequeue());
            orders.Add(order);
            Changed?.Invoke();
            return true;
        }

        public bool AnyWaiting(OrderStep step)
        {
            foreach (var o in orders) if (o.CanStart(step)) return true;
            return false;
        }

        // 2~4) 그 단계를 기다리는 가장 오래된 주문을 선점한다. 쌓기는 깨끗한 접시 1장과 다진 채소 1인분을 같이 확보한다.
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
                    if (PrepServings <= 0) return ClaimResult.NoPrep;
                    CleanPlates--;
                    o.PlateReserved = true;
                    PrepServings--;
                    o.PrepReserved = true;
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

        // 선점을 취소한다 (쌓기였다면 확보했던 접시와 다진 채소를 돌려준다).
        public bool ReleaseClaim(Order order, OrderStep step)
        {
            if (order == null || !orders.Contains(order) || !order.IsClaimed(step)) return false;

            order.Unclaim(step);
            if (step == OrderStep.Stack && order.PlateReserved)
            {
                order.PlateReserved = false;
                CleanPlates++;
            }
            if (step == OrderStep.Stack && order.PrepReserved)
            {
                order.PrepReserved = false;
                PrepServings = Math.Min(PrepServings + 1, MaxPrepServings);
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
            for (int i = 0; i < orders.Count; i++)
            {
                var o = orders[i];
                if (!o.ReadyToServe) continue;

                int stars = o.TotalStars;
                int payout = pricing.PriceOf(stars);
                result = new ServeResult(o.Id, stars, pricing.GradeOf(stars), payout, o.Info.Name);

                orders.RemoveAt(i);
                Money += payout;
                DirtyPlates++;
                ServedCount++;
                Changed?.Invoke();
                Served?.Invoke(result);
                return true;
            }
            return false;
        }

        // 5) 설거지: 완전히 닦은 접시 수만큼 깨끗한 접시로 되돌린다. 더러운 접시 수를 넘을 수 없다. 실제 복구된 수를 돌려준다.
        public int RecoverPlates(int cleaned)
        {
            int n = Math.Max(0, Math.Min(cleaned, DirtyPlates));
            if (n == 0) return 0;

            DirtyPlates -= n;
            CleanPlates += n;
            Changed?.Invoke();
            return n;
        }

        // 재료 손질: 다진 인분 수만큼 채운다. 최대치를 넘을 수 없다. 실제로 채운 수를 돌려준다.
        public int AddPrep(int servings)
        {
            int n = Math.Max(0, Math.Min(servings, PrepMissing));
            if (n == 0) return 0;

            PrepServings += n;
            Changed?.Invoke();
            return n;
        }

        public Order FindOrder(int orderId)
        {
            foreach (var o in orders) if (o.Id == orderId) return o;
            return null;
        }

        public KitchenSnapshot CreateSnapshot()
        {
            var ticketIndexes = new List<int>();
            foreach (var ticket in tickets) ticketIndexes.Add(ticket.MenuIndex);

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
                    PrepReserved = o.PrepReserved,
                };
            }

            return new KitchenSnapshot
            {
                Money = Money,
                CleanPlates = CleanPlates,
                DirtyPlates = DirtyPlates,
                PrepServings = PrepServings,
                ServedCount = ServedCount,
                Tickets = ticketIndexes.ToArray(),
                Orders = orderSnapshots,
            };
        }

        // 클라이언트의 복사본을 호스트 상태로 덮어쓴다. 열려 있는 화면이 쥐고 있을 수 있어 같은 주문은 객체를 유지한다.
        public void ApplySnapshot(KitchenSnapshot snapshot, Func<int, RecipeInfo> resolveRecipe)
        {
            Money = snapshot.Money;
            CleanPlates = snapshot.CleanPlates;
            DirtyPlates = snapshot.DirtyPlates;
            PrepServings = snapshot.PrepServings;
            ServedCount = snapshot.ServedCount;

            tickets.Clear();
            foreach (int index in snapshot.Tickets) tickets.Enqueue(resolveRecipe(index));

            var next = new List<Order>(snapshot.Orders.Length);
            foreach (var s in snapshot.Orders)
            {
                Order order = FindOrder(s.Id) ?? new Order(s.Id, resolveRecipe(s.MenuIndex));
                order.Restore(s.Stars, s.Claimed, s.PlateReserved, s.PrepReserved);
                next.Add(order);
            }
            orders.Clear();
            orders.AddRange(next);

            Changed?.Invoke();
        }
    }
}
