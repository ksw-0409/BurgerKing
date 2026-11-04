using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;
using BurgerCoop.Network;
using NUnit.Framework;

namespace BurgerCoop.Tests
{
    public class KitchenRulesTests
    {
        private const int Host = 0;
        private const int Client = 1;

        private static RecipeInfo Recipe(int index) =>
            new RecipeInfo("R" + index, new[] { IngredientType.Patty }, new[] { 1, 2, 3, 4, 5 },
                           PattyDoneness.Medium, index);

        private static KitchenState NewState(int plates = 4, int prep = 2) =>
            new KitchenState(plates, 3, PricingRules.Default, 4, prep);

        // 주문 하나를 쌓기 직전까지 진행한다.
        private static void TakeAndFinishBunPatty(KitchenRules rules)
        {
            rules.Interact(Host, StationId.Order);
            var bun = rules.Interact(Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            var patty = rules.Interact(Host, StationId.Patty);
            rules.Complete(Host, patty.SessionId, 2, 0);
        }

        [Test]
        public void FullOrderFlowEarnsMoneyAndDirtiesPlate()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            state.AddTicket(Recipe(0));

            TakeAndFinishBunPatty(rules);
            var stack = rules.Interact(Client, StationId.Stack);
            Assert.IsTrue(stack.Accepted);
            Assert.AreEqual(3, state.CleanPlates);
            rules.Complete(Client, stack.SessionId, 3, 0);

            var serve = rules.Interact(Client, StationId.Serve);
            Assert.IsTrue(serve.Accepted);
            Assert.IsTrue(serve.HasServe);
            Assert.AreEqual(8, serve.Serve.TotalStars);
            Assert.Greater(state.Money, 0);
            Assert.AreEqual(1, state.DirtyPlates);
        }

        [Test]
        public void SecondPlayerCannotClaimTheSameStep()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            state.AddTicket(Recipe(0));
            rules.Interact(Host, StationId.Order);

            Assert.IsTrue(rules.Interact(Host, StationId.Bun).Accepted);
            Assert.IsFalse(rules.Interact(Client, StationId.Bun).Accepted);
        }

        [Test]
        public void LastPlateGoesToFirstRequest()
        {
            var state = NewState(plates: 1);
            var rules = new KitchenRules(state);
            state.AddTicket(Recipe(0));
            state.AddTicket(Recipe(1));
            TakeAndFinishBunPatty(rules);
            TakeAndFinishBunPatty(rules);

            Assert.IsTrue(rules.Interact(Host, StationId.Stack).Accepted);
            var late = rules.Interact(Client, StationId.Stack);
            Assert.IsFalse(late.Accepted);
            Assert.AreEqual("NO CLEAN PLATE - WASH DISHES", late.Reason);
        }

        [Test]
        public void SinkAndBoardAllowOnePlayerAtATime()
        {
            var state = NewState(prep: 0);
            var rules = new KitchenRules(state);

            var first = rules.Interact(Host, StationId.Prep);
            Assert.IsTrue(first.Accepted);
            Assert.AreEqual(4, first.Amount);
            Assert.AreEqual("CUTTING BOARD IN USE", rules.Interact(Client, StationId.Prep).Reason);

            rules.Leave(Host, first.SessionId, 1);
            Assert.AreEqual(1, state.PrepServings);
            Assert.IsTrue(rules.Interact(Client, StationId.Prep).Accepted);
        }

        [Test]
        public void OnlySessionOwnerCanSubmit()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            state.AddTicket(Recipe(0));
            rules.Interact(Host, StationId.Order);
            var bun = rules.Interact(Host, StationId.Bun);

            Assert.IsNull(rules.Complete(Client, bun.SessionId, 3, 0));
            Assert.IsFalse(state.Orders[0].IsDone(OrderStep.Bun));

            Assert.IsNotNull(rules.Complete(Host, bun.SessionId, 3, 0));
            Assert.IsTrue(state.Orders[0].IsDone(OrderStep.Bun));

            // 같은 결과가 다시 와도 두 번 반영되지 않는다.
            Assert.IsNull(rules.Complete(Host, bun.SessionId, 0, 0));
            Assert.AreEqual(3, state.Orders[0].StarsOf(OrderStep.Bun));
        }

        [Test]
        public void OutOfRangeResultsAreClamped()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            state.AddTicket(Recipe(0));
            rules.Interact(Host, StationId.Order);
            var bun = rules.Interact(Host, StationId.Bun);

            rules.Complete(Host, bun.SessionId, 99, 0);

            Assert.AreEqual(3, state.Orders[0].StarsOf(OrderStep.Bun));
        }

        [Test]
        public void LeavingStackReturnsPlateAndPrep()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            state.AddTicket(Recipe(0));
            TakeAndFinishBunPatty(rules);
            int plates = state.CleanPlates;
            int prep = state.PrepServings;

            var stack = rules.Interact(Host, StationId.Stack);
            rules.Leave(Host, stack.SessionId, 0);

            Assert.AreEqual(plates, state.CleanPlates);
            Assert.AreEqual(prep, state.PrepServings);
            Assert.IsTrue(rules.Interact(Client, StationId.Stack).Accepted);
        }

        [Test]
        public void SnapshotRoundTripMatches()
        {
            var host = NewState();
            var rules = new KitchenRules(host);
            host.AddTicket(Recipe(0));
            host.AddTicket(Recipe(1));
            host.AddTicket(Recipe(2));
            TakeAndFinishBunPatty(rules);
            rules.Interact(Host, StationId.Stack);

            var client = NewState(plates: 0, prep: 0);
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            Assert.AreEqual(host.CleanPlates, client.CleanPlates);
            Assert.AreEqual(host.PrepServings, client.PrepServings);
            Assert.AreEqual(2, client.PendingTickets);
            Assert.AreEqual(1, client.Orders.Count);

            var a = host.Orders[0];
            var b = client.Orders[0];
            Assert.AreEqual(a.Id, b.Id);
            Assert.AreEqual(a.Info.MenuIndex, b.Info.MenuIndex);
            Assert.AreEqual(a.StarsOf(OrderStep.Bun), b.StarsOf(OrderStep.Bun));
            Assert.AreEqual(a.StarsOf(OrderStep.Patty), b.StarsOf(OrderStep.Patty));
            Assert.AreEqual(a.IsClaimed(OrderStep.Stack), b.IsClaimed(OrderStep.Stack));
            Assert.AreEqual(a.PlateReserved, b.PlateReserved);
        }

        [Test]
        public void SnapshotKeepsExistingOrderObject()
        {
            var host = NewState();
            var rules = new KitchenRules(host);
            host.AddTicket(Recipe(0));
            rules.Interact(Host, StationId.Order);

            var client = NewState();
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);
            var held = client.Orders[0];

            var bun = rules.Interact(Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            Assert.AreSame(held, client.Orders[0]);
            Assert.AreEqual(3, held.StarsOf(OrderStep.Bun));
        }

        [Test]
        public void OrderLimitBlocksTakingMoreTickets()
        {
            var state = new KitchenState(4, 3, PricingRules.Default, 4, 2, maxActiveOrders: 1);
            var rules = new KitchenRules(state);
            state.AddTicket(Recipe(0));
            state.AddTicket(Recipe(1));

            Assert.IsTrue(rules.Interact(Host, StationId.Order).Accepted);
            Assert.AreEqual("TOO MANY ORDERS - FINISH SOME FIRST", rules.Interact(Client, StationId.Order).Reason);
            Assert.AreEqual(1, state.PendingTickets);
        }

        // 설정 상한(주문서 64, 주문 64)을 모두 채워도 스냅샷이 패킷 하나에 들어가야 한다. 조각내기가 없기 때문이다.
        [Test]
        public void LargestSnapshotFitsInOnePacket()
        {
            const int limit = 64;
            var state = new KitchenState(4, limit, PricingRules.Default, 4, 2, limit);
            for (int i = 0; i < limit; i++)
            {
                state.AddTicket(Recipe(i));
                Assert.IsTrue(state.TryTakeTicket(out _));
            }
            for (int i = 0; i < limit; i++) state.AddTicket(Recipe(i));

            byte[] packet = NetMessages.StateSnapshot(state.CreateSnapshot());
            Assert.LessOrEqual(packet.Length, ReliableChannel.MaxPayload);
        }

        [Test]
        public void SnapshotRemovesServedOrders()
        {
            var host = NewState();
            var rules = new KitchenRules(host);
            host.AddTicket(Recipe(0));
            TakeAndFinishBunPatty(rules);
            var client = NewState();
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            var stack = rules.Interact(Host, StationId.Stack);
            rules.Complete(Host, stack.SessionId, 3, 0);
            rules.Interact(Host, StationId.Serve);
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            Assert.AreEqual(0, client.Orders.Count);
            Assert.AreEqual(host.Money, client.Money);
            Assert.AreEqual(host.DirtyPlates, client.DirtyPlates);
        }
    }
}
