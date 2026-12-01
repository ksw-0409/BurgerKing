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

        private static KitchenState NewState(int plates = 4) =>
            new KitchenState(plates, PricingRules.Default);

        private static void AddOrder(KitchenState state, int recipe) =>
            Assert.IsTrue(state.TryAddOrder(Recipe(recipe), out _));

        // 쌓기대에 재료 3종을 놓는다. 이미 놓인 재료는 건너뛴다.
        private static void FillTray(KitchenRules rules)
        {
            foreach (var item in KitchenState.TrayItems) rules.UseSpot(ItemSpot.Tray, item);
        }

        // 주문 하나를 쌓기 직전까지 진행한다 (번, 패티를 끝내고 쌓기대를 채운다).
        private static void TakeAndFinishBunPatty(KitchenRules rules)
        {
            FillTray(rules);
            var bun = rules.Interact(Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            rules.UseSpot(ItemSpot.BunOutput, CarryItem.None);     // 조리대 위 결과물을 집어 간다
            var patty = rules.Interact(Host, StationId.Patty);
            rules.Complete(Host, patty.SessionId, 2, 0);
            rules.UseSpot(ItemSpot.PattyOutput, CarryItem.None);
        }

        [Test]
        public void FullOrderFlowEarnsMoneyAndDirtiesPlate()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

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
            AddOrder(state, 0);

            Assert.IsTrue(rules.Interact(Host, StationId.Bun).Accepted);
            Assert.IsFalse(rules.Interact(Client, StationId.Bun).Accepted);
        }

        [Test]
        public void LastPlateGoesToFirstRequest()
        {
            var state = NewState(plates: 1);
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            AddOrder(state, 1);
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
            var state = NewState();
            var rules = new KitchenRules(state);

            var first = rules.Interact(Host, StationId.Prep);
            Assert.IsTrue(first.Accepted);
            Assert.AreEqual(1, first.Amount);
            Assert.AreEqual("CUTTING BOARD IN USE", rules.Interact(Client, StationId.Prep).Reason);

            rules.Leave(Host, first.SessionId, 0);
            Assert.IsTrue(rules.Interact(Client, StationId.Prep).Accepted);
        }

        [Test]
        public void OnlySessionOwnerCanSubmit()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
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
            AddOrder(state, 0);
            var bun = rules.Interact(Host, StationId.Bun);

            rules.Complete(Host, bun.SessionId, 99, 0);

            Assert.AreEqual(3, state.Orders[0].StarsOf(OrderStep.Bun));
        }

        [Test]
        public void LeavingStackReturnsPlateAndTray()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            TakeAndFinishBunPatty(rules);
            int plates = state.CleanPlates;

            var stack = rules.Interact(Host, StationId.Stack);
            Assert.IsFalse(state.TrayFull);   // 쌓기를 시작하면 쌓기대가 빈다
            rules.Leave(Host, stack.SessionId, 0);

            Assert.AreEqual(plates, state.CleanPlates);
            Assert.IsTrue(state.TrayFull);
            Assert.IsTrue(rules.Interact(Client, StationId.Stack).Accepted);
        }

        [Test]
        public void SnapshotRoundTripMatches()
        {
            var host = NewState();
            var rules = new KitchenRules(host);
            AddOrder(host, 0);
            AddOrder(host, 1);
            AddOrder(host, 2);
            TakeAndFinishBunPatty(rules);
            rules.Interact(Host, StationId.Stack);

            rules.UseSpot(ItemSpot.Pass0, CarryItem.Meat);

            var client = NewState(plates: 0);
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            Assert.AreEqual(host.CleanPlates, client.CleanPlates);
            Assert.AreEqual(host.TrayFull, client.TrayFull);
            Assert.AreEqual(CarryItem.Meat, client.PassItem(0));
            Assert.AreEqual(3, client.Orders.Count);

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
            AddOrder(host, 0);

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
        public void RuinedPattyMustBeGrilledAgain()
        {
            var state = NewState();
            var rules = new KitchenRules(state, minPattyStars: 2);
            AddOrder(state, 0);

            var first = rules.Interact(Host, StationId.Patty);
            Assert.AreEqual("PATTY RUINED - GRILL A NEW ONE", rules.Complete(Host, first.SessionId, 1, 0));
            Assert.IsFalse(state.Orders[0].IsDone(OrderStep.Patty));

            var again = rules.Interact(Client, StationId.Patty);
            Assert.IsTrue(again.Accepted);
            rules.Complete(Client, again.SessionId, 2, 0);
            Assert.AreEqual(2, state.Orders[0].StarsOf(OrderStep.Patty));
        }

        [Test]
        public void ProductWaitsOnStationUntilTaken()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            AddOrder(state, 1);

            var bun = rules.Interact(Host, StationId.Bun);
            Assert.AreEqual("BUN IN USE", rules.Interact(Client, StationId.Bun).Reason);
            rules.Complete(Host, bun.SessionId, 3, 0);
            Assert.AreEqual(CarryItem.CutBun, state.OutputOf(StationId.Bun));
            Assert.AreEqual("TAKE THE CUT BUN FIRST", rules.Interact(Client, StationId.Bun).Reason);

            Assert.AreEqual("HANDS FULL", rules.UseSpot(ItemSpot.BunOutput, CarryItem.Meat).Reason);
            var take = rules.UseSpot(ItemSpot.BunOutput, CarryItem.None);
            Assert.IsTrue(take.Accepted);
            Assert.AreEqual(CarryItem.CutBun, take.Held.Item);
            Assert.IsTrue(rules.Interact(Client, StationId.Bun).Accepted);
        }

        [Test]
        public void StackLeavesBurgerOnStation()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            TakeAndFinishBunPatty(rules);

            var stack = rules.Interact(Host, StationId.Stack);
            rules.Complete(Host, stack.SessionId, 3, 0);
            Assert.AreEqual(CarryItem.Burger, state.OutputOf(StationId.Stack));
        }

        [Test]
        public void PassHoldsOneItemPerSlot()
        {
            var state = NewState();
            var rules = new KitchenRules(state);

            Assert.IsTrue(rules.UseSpot(ItemSpot.Pass0, CarryItem.Meat).Accepted);
            Assert.IsTrue(rules.UseSpot(ItemSpot.Pass0 + 1, CarryItem.CutBun).Accepted);
            Assert.AreEqual("PASS IS FULL", rules.UseSpot(ItemSpot.Pass0, CarryItem.Veggie).Reason);

            var take = rules.UseSpot(ItemSpot.Pass0, CarryItem.None);
            Assert.IsTrue(take.Accepted);
            Assert.AreEqual(CarryItem.Meat, take.Held.Item);
            Assert.AreEqual(CarryItem.None, state.PassItem(0));
            Assert.AreEqual("NOTHING HERE", rules.UseSpot(ItemSpot.Pass0, CarryItem.None).Reason);
        }

        [Test]
        public void DirtyPlatesAreTakenAllAtOnceFromTheReturn()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            state.ReturnDirtyPlates(3);

            Assert.AreEqual("HANDS FULL", rules.UseSpot(ItemSpot.PlateReturn, CarryItem.Meat).Reason);
            var take = rules.UseSpot(ItemSpot.PlateReturn, CarryItem.None);
            Assert.IsTrue(take.Accepted);
            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 3), take.Held);
            Assert.AreEqual(0, state.DirtyPlates);
            Assert.AreEqual("NO DIRTY PLATES", rules.UseSpot(ItemSpot.PlateReturn, CarryItem.None).Reason);
        }

        [Test]
        public void WashedPlatesWaitAtTheSinkAndStockTheTray()
        {
            var state = NewState(0);
            var rules = new KitchenRules(state);

            var dish = rules.Interact(Host, StationId.Dish);
            Assert.IsTrue(dish.Accepted);
            rules.Complete(Host, dish.SessionId, 3, 2);
            Assert.AreEqual(new ItemStack(CarryItem.CleanPlate, 2), state.OutputStack(StationId.Dish));

            var take = rules.UseSpot(ItemSpot.DishOutput, CarryItem.None);
            Assert.AreEqual(new ItemStack(CarryItem.CleanPlate, 2), take.Held);

            var place = rules.UseSpot(ItemSpot.Tray, take.Held);
            Assert.IsTrue(place.Accepted);
            Assert.IsTrue(place.Held.IsEmpty);
            Assert.AreEqual(2, state.CleanPlates);
        }

        [Test]
        public void PlatesGoOnTheirOwnPass()
        {
            var state = NewState();
            var rules = new KitchenRules(state);

            Assert.IsFalse(rules.UseSpot(ItemSpot.Pass0, new ItemStack(CarryItem.DirtyPlate, 2)).Accepted);
            Assert.IsTrue(rules.UseSpot(ItemSpot.DirtyPlatePass, new ItemStack(CarryItem.DirtyPlate, 2)).Accepted);
            Assert.IsTrue(rules.UseSpot(ItemSpot.DirtyPlatePass, new ItemStack(CarryItem.DirtyPlate, 3)).Accepted);
            Assert.AreEqual(5, state.DirtyPlatesOnPass);
            Assert.IsFalse(rules.UseSpot(ItemSpot.DirtyPlatePass, new ItemStack(CarryItem.CleanPlate, 1)).Accepted);

            var take = rules.UseSpot(ItemSpot.DirtyPlatePass, CarryItem.None);
            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 5), take.Held);
            Assert.AreEqual(0, state.DirtyPlatesOnPass);
        }

        [Test]
        public void PutBackReturnsToWhereItWasTaken()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            ItemSpot[] fromStorage = { ItemSpot.Storage };

            // 창고 -> 전달대 0 -> 상대 손. Esc면 전달대 0으로 돌아간다
            rules.UseSpot(ItemSpot.Pass0, new ItemStack(CarryItem.Meat, 1), fromStorage);
            var take = rules.UseSpot(ItemSpot.Pass0, CarryItem.None);
            CollectionAssert.AreEqual(new[] { ItemSpot.Storage, ItemSpot.Pass0 }, take.Trail);

            Assert.IsTrue(rules.ReturnItem(take.Held, take.Trail).Accepted);
            Assert.AreEqual(CarryItem.Meat, state.PassItem(0));
        }

        [Test]
        public void PutBackFallsBackToThePreviousSpot()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

            // 번 조리대 결과물 -> 전달대 0 -> 손. 전달대 0이 막히면 번 조리대 위로 돌아간다
            var bun = rules.Interact(Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            var fromStation = rules.UseSpot(ItemSpot.BunOutput, CarryItem.None);
            rules.UseSpot(ItemSpot.Pass0, fromStation.Held, fromStation.Trail);
            var take = rules.UseSpot(ItemSpot.Pass0, CarryItem.None);
            rules.UseSpot(ItemSpot.Pass0, CarryItem.Meat);

            Assert.IsTrue(rules.ReturnItem(take.Held, take.Trail).Accepted);
            Assert.AreEqual(CarryItem.CutBun, state.OutputOf(StationId.Bun));
            Assert.AreEqual(CarryItem.Meat, state.PassItem(0));
        }

        [Test]
        public void PutBackKeepsItemWhenEverySpotIsTaken()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            rules.UseSpot(ItemSpot.Pass0, CarryItem.Veggie);

            var outcome = rules.ReturnItem(new ItemStack(CarryItem.Meat, 1), new[] { ItemSpot.Pass0 });
            Assert.IsFalse(outcome.Accepted);
            Assert.AreEqual(KitchenRules.CantPutBackReason, outcome.Reason);
        }

        [Test]
        public void StackNeedsFullTray()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            var bun = rules.Interact(Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            var patty = rules.Interact(Host, StationId.Patty);
            rules.Complete(Host, patty.SessionId, 2, 0);

            Assert.IsFalse(rules.UseSpot(ItemSpot.Tray, CarryItem.Meat).Accepted);
            Assert.IsTrue(rules.UseSpot(ItemSpot.Tray, CarryItem.CutBun).Accepted);
            Assert.AreEqual("ALREADY ON THE TRAY", rules.UseSpot(ItemSpot.Tray, CarryItem.CutBun).Reason);
            Assert.IsFalse(rules.Interact(Host, StationId.Stack).Accepted);

            rules.UseSpot(ItemSpot.Tray, CarryItem.ChoppedVeggie);
            rules.UseSpot(ItemSpot.Tray, CarryItem.CookedPatty);
            Assert.IsTrue(rules.Interact(Host, StationId.Stack).Accepted);
        }

        [Test]
        public void OrderLimitBlocksMoreOrders()
        {
            var state = NewState();

            for (int i = 0; i < 4; i++) AddOrder(state, i);

            Assert.IsFalse(state.HasOrderRoom);
            Assert.IsFalse(state.TryAddOrder(Recipe(4), out _));
            Assert.AreEqual(4, state.Orders.Count);
        }

        [Test]
        public void ServingMakesRoomForANewOrder()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            for (int i = 0; i < 4; i++) AddOrder(state, i);

            TakeAndFinishBunPatty(rules);
            var stack = rules.Interact(Host, StationId.Stack);
            rules.Complete(Host, stack.SessionId, 3, 0);
            rules.Interact(Host, StationId.Serve);

            Assert.IsTrue(state.HasOrderRoom);
            Assert.IsTrue(state.TryAddOrder(Recipe(4), out Order added));
            Assert.AreEqual(5, added.Id);
        }

        // 설정 상한(주문 64)을 모두 채워도 스냅샷이 TCP 프레임 하나의 상한 안에 들어가야 한다.
        [Test]
        public void LargestSnapshotFitsInOnePacket()
        {
            const int limit = 64;
            var state = new KitchenState(4, PricingRules.Default, 2, limit);
            for (int i = 0; i < limit; i++) Assert.IsTrue(state.TryAddOrder(Recipe(i), out _));

            byte[] packet = NetMessages.StateSnapshot(state.CreateSnapshot());
            Assert.LessOrEqual(packet.Length, NetPeer.MaxReliablePayload);
        }

        [Test]
        public void SnapshotRemovesServedOrders()
        {
            var host = NewState();
            var rules = new KitchenRules(host);
            AddOrder(host, 0);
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

        // --- 플레이어가 나갔다 다시 들어오는 경우 ---

        // 나간 플레이어의 쌓기는 선점이 풀리고 접시와 쌓기대가 돌아와, 남은 사람이 이어서 할 수 있어야 한다.
        [Test]
        public void AbandonReleasesStackClaimForOtherPlayer()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            TakeAndFinishBunPatty(rules);
            int plates = state.CleanPlates;

            Assert.IsTrue(rules.Interact(Client, StationId.Stack).Accepted);
            Assert.AreEqual(1, rules.AbandonSessions(Client));

            Assert.AreEqual(plates, state.CleanPlates);
            Assert.IsTrue(state.TrayFull);
            Assert.IsTrue(rules.Interact(Host, StationId.Stack).Accepted);
        }

        // 설거지통과 도마 점유가 풀리고, 번 선점도 풀려 같은 주문의 번을 다시 할 수 있어야 한다.
        [Test]
        public void AbandonFreesSinkBoardAndBunClaim()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

            Assert.IsTrue(rules.Interact(Client, StationId.Dish).Accepted);
            Assert.IsTrue(rules.Interact(Client, StationId.Bun).Accepted);
            Assert.IsFalse(rules.Interact(Host, StationId.Dish).Accepted);

            Assert.AreEqual(2, rules.AbandonSessions(Client));
            Assert.AreEqual(CarryItem.None, state.OutputOf(StationId.Dish));   // 진행도 없이 닫혀 닦은 접시가 생기지 않는다
            Assert.IsTrue(rules.Interact(Host, StationId.Dish).Accepted);
            Assert.IsTrue(rules.Interact(Host, StationId.Bun).Accepted);
        }

        // 다른 플레이어의 세션은 건드리지 않는다.
        [Test]
        public void AbandonKeepsOtherPlayersSessions()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            var sink = rules.Interact(Host, StationId.Dish);

            Assert.AreEqual(0, rules.AbandonSessions(Client));
            Assert.IsNotNull(rules.Complete(Host, sink.SessionId, 3, 2));
        }

        // 미니게임 중에 나가면 미니게임을 시작하기 직전에 들던 물건으로 돌아간다.
        [Test]
        public void RecordRestoresItemHeldBeforeMiniGame()
        {
            var record = new PlayerSlotRecord();
            var trail = new[] { ItemSpot.Storage };
            record.SetHeld(new ItemStack(CarryItem.Bun, 1), trail);
            record.OnSessionOpened(7);
            record.SetHeld(ItemStack.Empty, null);   // 미니게임이 열리며 번을 썼다

            Assert.AreEqual(7, record.OnLeft());
            Assert.AreEqual(CarryItem.Bun, record.Held.Item);
            CollectionAssert.AreEqual(trail, record.Trail);
            Assert.AreEqual(0, record.ActiveSessionId);
        }

        // 미니게임을 끝낸 뒤 나가면 지금 든 물건을 그대로 둔다.
        [Test]
        public void RecordKeepsCurrentItemAfterMiniGameClosed()
        {
            var record = new PlayerSlotRecord();
            record.SetHeld(new ItemStack(CarryItem.DirtyPlate, 3), null);
            record.OnSessionOpened(4);
            record.SetHeld(ItemStack.Empty, null);
            record.OnSessionClosed(4);
            record.SetHeld(new ItemStack(CarryItem.CleanPlate, 3), new[] { ItemSpot.DishOutput });

            Assert.AreEqual(0, record.OnLeft());
            Assert.AreEqual(CarryItem.CleanPlate, record.Held.Item);
            Assert.AreEqual(3, record.Held.Count);
        }

        [Test]
        public void MatchStartRoundTrip()
        {
            var sent = new MatchStartMessage
            {
                TimeLeft = 42.5f, X = 1.5f, Y = -2f, HostX = -4f, HostY = 0.25f,
                Held = new ItemStack(CarryItem.DirtyPlate, 2),
                Trail = new[] { ItemSpot.PlateReturn },
                Rejoin = true,
            };
            byte[] packet = NetMessages.MatchStart(sent);

            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(packet)))
            {
                Assert.AreEqual(NetMessageType.MatchStart, (NetMessageType)r.ReadByte());
                var got = NetMessages.ReadMatchStart(r);
                Assert.AreEqual(sent.TimeLeft, got.TimeLeft);
                Assert.AreEqual(sent.X, got.X);
                Assert.AreEqual(sent.HostY, got.HostY);
                Assert.AreEqual(sent.Held.Item, got.Held.Item);
                Assert.AreEqual(sent.Held.Count, got.Held.Count);
                CollectionAssert.AreEqual(sent.Trail, got.Trail);
                Assert.IsTrue(got.Rejoin);
            }
        }
    }
}
