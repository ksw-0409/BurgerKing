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

        // 테스트 준비: 손의 물건은 호스트 상태가 원본이므로 상태에 바로 쥐여 준다.
        private static void Hold(KitchenState state, int player, CarryItem item, int count = 1, params ItemSpot[] trail) =>
            state.SetHeld(player, new ItemStack(item, count), trail);

        // 그 장소에 필요한 물건을 쥐여 주고 상호작용한다. count는 설거지 접시 수다.
        private static InteractOutcome Open(KitchenRules rules, KitchenState state, int player, StationId station, int count = 1)
        {
            CarryItem need = NeededItem(station);
            if (need != CarryItem.None) Hold(state, player, need, count);
            return rules.Interact(player, station);
        }

        private static CarryItem NeededItem(StationId station)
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

        // 물건을 쥐여 주고 그 자리에 놓는다.
        private static ItemOutcome Place(KitchenRules rules, KitchenState state, int player, ItemSpot spot, CarryItem item, int count = 1)
        {
            Hold(state, player, item, count);
            return rules.UseSpot(player, spot);
        }

        // 빈손으로 그 자리의 물건을 집는다.
        private static ItemOutcome Take(KitchenRules rules, KitchenState state, int player, ItemSpot spot)
        {
            state.SetHeld(player, ItemStack.Empty, null);
            return rules.UseSpot(player, spot);
        }

        // 쌓기대에 재료 3종을 놓는다. 이미 놓인 재료는 건너뛴다.
        private static void FillTray(KitchenRules rules, KitchenState state)
        {
            foreach (var item in KitchenState.TrayItems) Place(rules, state, Host, ItemSpot.Tray, item);
            state.SetHeld(Host, ItemStack.Empty, null);
        }

        // 주문 하나를 쌓기 직전까지 진행한다 (번, 패티를 끝내고 쌓기대를 채운다).
        private static void TakeAndFinishBunPatty(KitchenRules rules, KitchenState state)
        {
            FillTray(rules, state);
            var bun = Open(rules, state, Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            Take(rules, state, Host, ItemSpot.BunOutput);     // 조리대 위 결과물을 집어 간다
            var patty = Open(rules, state, Host, StationId.Patty);
            rules.Complete(Host, patty.SessionId, 2, 0);
            Take(rules, state, Host, ItemSpot.PattyOutput);
            state.SetHeld(Host, ItemStack.Empty, null);
        }

        [Test]
        public void FullOrderFlowEarnsMoneyAndDirtiesPlate()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

            TakeAndFinishBunPatty(rules, state);
            var stack = rules.Interact(Client, StationId.Stack);
            Assert.IsTrue(stack.Accepted);
            Assert.AreEqual(3, state.CleanPlates);
            rules.Complete(Client, stack.SessionId, 3, 0);

            var serve = Open(rules, state, Client, StationId.Serve);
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

            Assert.IsTrue(Open(rules, state, Host, StationId.Bun).Accepted);
            Assert.IsFalse(Open(rules, state, Client, StationId.Bun).Accepted);
        }

        [Test]
        public void LastPlateGoesToFirstRequest()
        {
            var state = NewState(plates: 1);
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            AddOrder(state, 1);
            TakeAndFinishBunPatty(rules, state);
            TakeAndFinishBunPatty(rules, state);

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

            var first = Open(rules, state, Host, StationId.Prep);
            Assert.IsTrue(first.Accepted);
            Assert.AreEqual(1, first.Amount);
            Assert.AreEqual("CUTTING BOARD IN USE", Open(rules, state, Client, StationId.Prep).Reason);

            rules.Leave(Host, first.SessionId, 0);
            Assert.IsTrue(Open(rules, state, Client, StationId.Prep).Accepted);
        }

        [Test]
        public void OnlySessionOwnerCanSubmit()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            var bun = Open(rules, state, Host, StationId.Bun);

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
            var bun = Open(rules, state, Host, StationId.Bun);

            rules.Complete(Host, bun.SessionId, 99, 0);

            Assert.AreEqual(3, state.Orders[0].StarsOf(OrderStep.Bun));
        }

        [Test]
        public void LeavingStackReturnsPlateAndTray()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            TakeAndFinishBunPatty(rules, state);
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
            TakeAndFinishBunPatty(rules, host);
            rules.Interact(Host, StationId.Stack);

            Place(rules, host, Client, ItemSpot.Pass0, CarryItem.Meat);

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

            var bun = Open(rules, host, Host, StationId.Bun);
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

            var first = Open(rules, state, Host, StationId.Patty);
            Assert.AreEqual("PATTY RUINED - GRILL A NEW ONE", rules.Complete(Host, first.SessionId, 1, 0));
            Assert.IsFalse(state.Orders[0].IsDone(OrderStep.Patty));

            var again = Open(rules, state, Client, StationId.Patty);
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

            var bun = Open(rules, state, Host, StationId.Bun);
            Assert.AreEqual("BUN IN USE", Open(rules, state, Client, StationId.Bun).Reason);
            rules.Complete(Host, bun.SessionId, 3, 0);
            Assert.AreEqual(CarryItem.CutBun, state.OutputOf(StationId.Bun));
            Assert.AreEqual("TAKE THE CUT BUN FIRST", Open(rules, state, Client, StationId.Bun).Reason);

            Hold(state, Client, CarryItem.Meat);
            Assert.AreEqual("HANDS FULL", rules.UseSpot(Client, ItemSpot.BunOutput).Reason);
            var take = Take(rules, state, Client, ItemSpot.BunOutput);
            Assert.IsTrue(take.Accepted);
            Assert.AreEqual(CarryItem.CutBun, state.HeldOf(Client).Item);
            Assert.IsTrue(Open(rules, state, Client, StationId.Bun).Accepted);
        }

        [Test]
        public void StackLeavesBurgerOnStation()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            TakeAndFinishBunPatty(rules, state);

            var stack = rules.Interact(Host, StationId.Stack);
            rules.Complete(Host, stack.SessionId, 3, 0);
            Assert.AreEqual(CarryItem.Burger, state.OutputOf(StationId.Stack));
        }

        [Test]
        public void PassHoldsOneItemPerSlot()
        {
            var state = NewState();
            var rules = new KitchenRules(state);

            Assert.IsTrue(Place(rules, state, Host, ItemSpot.Pass0, CarryItem.Meat).Accepted);
            Assert.IsTrue(Place(rules, state, Host, ItemSpot.Pass0 + 1, CarryItem.CutBun).Accepted);
            Assert.AreEqual("PASS IS FULL", Place(rules, state, Host, ItemSpot.Pass0, CarryItem.Veggie).Reason);

            var take = Take(rules, state, Host, ItemSpot.Pass0);
            Assert.IsTrue(take.Accepted);
            Assert.AreEqual(CarryItem.Meat, state.HeldOf(Host).Item);
            Assert.AreEqual(CarryItem.None, state.PassItem(0));
            Assert.AreEqual("NOTHING HERE", Take(rules, state, Host, ItemSpot.Pass0).Reason);
        }

        [Test]
        public void DirtyPlatesAreTakenAllAtOnceFromTheReturn()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            state.ReturnDirtyPlates(3);

            Hold(state, Host, CarryItem.Meat);
            Assert.AreEqual("HANDS FULL", rules.UseSpot(Host, ItemSpot.PlateReturn).Reason);
            var take = Take(rules, state, Host, ItemSpot.PlateReturn);
            Assert.IsTrue(take.Accepted);
            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 3), state.HeldOf(Host));
            Assert.AreEqual(0, state.DirtyPlates);
            Assert.AreEqual("NO DIRTY PLATES", Take(rules, state, Host, ItemSpot.PlateReturn).Reason);
        }

        [Test]
        public void WashedPlatesWaitAtTheSinkAndStockTheTray()
        {
            var state = NewState(0);
            var rules = new KitchenRules(state);

            var dish = Open(rules, state, Host, StationId.Dish, count: 2);
            Assert.IsTrue(dish.Accepted);
            rules.Complete(Host, dish.SessionId, 3, 2);
            Assert.AreEqual(new ItemStack(CarryItem.CleanPlate, 2), state.OutputStack(StationId.Dish));

            Take(rules, state, Host, ItemSpot.DishOutput);
            Assert.AreEqual(new ItemStack(CarryItem.CleanPlate, 2), state.HeldOf(Host));

            var place = rules.UseSpot(Host, ItemSpot.Tray);
            Assert.IsTrue(place.Accepted);
            Assert.IsTrue(state.HeldOf(Host).IsEmpty);
            Assert.AreEqual(2, state.CleanPlates);
        }

        [Test]
        public void PlatesGoOnTheirOwnPass()
        {
            var state = NewState();
            var rules = new KitchenRules(state);

            Assert.IsFalse(Place(rules, state, Host, ItemSpot.Pass0, CarryItem.DirtyPlate, 2).Accepted);
            Assert.IsTrue(Place(rules, state, Host, ItemSpot.DirtyPlatePass, CarryItem.DirtyPlate, 2).Accepted);
            Assert.IsTrue(Place(rules, state, Host, ItemSpot.DirtyPlatePass, CarryItem.DirtyPlate, 3).Accepted);
            Assert.AreEqual(5, state.DirtyPlatesOnPass);
            Assert.IsFalse(Place(rules, state, Host, ItemSpot.DirtyPlatePass, CarryItem.CleanPlate, 1).Accepted);

            Take(rules, state, Host, ItemSpot.DirtyPlatePass);
            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 5), state.HeldOf(Host));
            Assert.AreEqual(0, state.DirtyPlatesOnPass);
        }

        [Test]
        public void PutBackReturnsToWhereItWasTaken()
        {
            var state = NewState();
            var rules = new KitchenRules(state);

            // 창고 -> 전달대 0 -> 상대 손. Esc면 전달대 0으로 돌아간다
            Hold(state, Host, CarryItem.Meat, 1, ItemSpot.Storage);
            rules.UseSpot(Host, ItemSpot.Pass0);
            Take(rules, state, Client, ItemSpot.Pass0);
            CollectionAssert.AreEqual(new[] { ItemSpot.Storage, ItemSpot.Pass0 }, state.TrailOf(Client));

            Assert.IsTrue(rules.ReturnItem(Client).Accepted);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
            Assert.AreEqual(CarryItem.Meat, state.PassItem(0));
        }

        [Test]
        public void PutBackFallsBackToThePreviousSpot()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

            // 번 조리대 결과물 -> 전달대 0 -> 손. 전달대 0이 막히면 번 조리대 위로 돌아간다
            var bun = Open(rules, state, Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            Take(rules, state, Host, ItemSpot.BunOutput);
            rules.UseSpot(Host, ItemSpot.Pass0);
            Take(rules, state, Client, ItemSpot.Pass0);
            Place(rules, state, Host, ItemSpot.Pass0, CarryItem.Meat);

            Assert.IsTrue(rules.ReturnItem(Client).Accepted);
            Assert.AreEqual(CarryItem.CutBun, state.OutputOf(StationId.Bun));
            Assert.AreEqual(CarryItem.Meat, state.PassItem(0));
        }

        [Test]
        public void PutBackKeepsItemWhenEverySpotIsTaken()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            Place(rules, state, Host, ItemSpot.Pass0, CarryItem.Veggie);

            Hold(state, Client, CarryItem.Meat, 1, ItemSpot.Pass0);
            var outcome = rules.ReturnItem(Client);
            Assert.IsFalse(outcome.Accepted);
            Assert.AreEqual(KitchenRules.CantPutBackReason, outcome.Reason);
            Assert.AreEqual(CarryItem.Meat, state.HeldOf(Client).Item);
        }

        [Test]
        public void StackNeedsFullTray()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            var bun = Open(rules, state, Host, StationId.Bun);
            rules.Complete(Host, bun.SessionId, 3, 0);
            var patty = Open(rules, state, Host, StationId.Patty);
            rules.Complete(Host, patty.SessionId, 2, 0);

            Assert.IsFalse(Place(rules, state, Host, ItemSpot.Tray, CarryItem.Meat).Accepted);
            Assert.IsTrue(Place(rules, state, Host, ItemSpot.Tray, CarryItem.CutBun).Accepted);
            Assert.AreEqual("ALREADY ON THE TRAY", Place(rules, state, Host, ItemSpot.Tray, CarryItem.CutBun).Reason);
            Assert.IsFalse(rules.Interact(Host, StationId.Stack).Accepted);

            Place(rules, state, Host, ItemSpot.Tray, CarryItem.ChoppedVeggie);
            Place(rules, state, Host, ItemSpot.Tray, CarryItem.CookedPatty);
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

            TakeAndFinishBunPatty(rules, state);
            var stack = rules.Interact(Host, StationId.Stack);
            rules.Complete(Host, stack.SessionId, 3, 0);
            Open(rules, state, Host, StationId.Serve);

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
            var longTrail = new ItemSpot[ItemTrail.MaxLength];
            for (int p = 0; p < KitchenState.PlayerCount; p++) Hold(state, p, CarryItem.DirtyPlate, 255, longTrail);

            byte[] packet = NetMessages.StateSnapshot(state.CreateSnapshot());
            Assert.LessOrEqual(packet.Length, NetPeer.MaxReliablePayload);
        }

        [Test]
        public void SnapshotRemovesServedOrders()
        {
            var host = NewState();
            var rules = new KitchenRules(host);
            AddOrder(host, 0);
            TakeAndFinishBunPatty(rules, host);
            var client = NewState();
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            var stack = rules.Interact(Host, StationId.Stack);
            rules.Complete(Host, stack.SessionId, 3, 0);
            Open(rules, host, Host, StationId.Serve);
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            Assert.AreEqual(0, client.Orders.Count);
            Assert.AreEqual(host.Money, client.Money);
            Assert.AreEqual(host.DirtyPlates, client.DirtyPlates);
        }

        // --- 손의 물건: 호스트 상태가 원본이다 ---

        [Test]
        public void SnapshotCarriesHands()
        {
            var host = NewState();
            Hold(host, Client, CarryItem.DirtyPlate, 3, ItemSpot.PlateReturn);
            Hold(host, Host, CarryItem.Bun, 1, ItemSpot.Storage);

            var client = NewState();
            client.ApplySnapshot(host.CreateSnapshot(), Recipe);

            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 3), client.HeldOf(Client));
            CollectionAssert.AreEqual(new[] { ItemSpot.PlateReturn }, client.TrailOf(Client));
            Assert.AreEqual(new ItemStack(CarryItem.Bun, 1), client.HeldOf(Host));
            CollectionAssert.AreEqual(new[] { ItemSpot.Storage }, client.TrailOf(Host));
        }

        [Test]
        public void SnapshotMessageCarriesHands()
        {
            var host = NewState();
            Hold(host, Client, CarryItem.Meat, 1, ItemSpot.Storage, ItemSpot.Pass0);
            byte[] packet = NetMessages.StateSnapshot(host.CreateSnapshot());

            var client = NewState();
            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(packet)))
            {
                Assert.AreEqual(NetMessageType.StateSnapshot, (NetMessageType)r.ReadByte());
                client.ApplySnapshot(NetMessages.ReadStateSnapshot(r), Recipe);
            }

            Assert.AreEqual(new ItemStack(CarryItem.Meat, 1), client.HeldOf(Client));
            CollectionAssert.AreEqual(new[] { ItemSpot.Storage, ItemSpot.Pass0 }, client.TrailOf(Client));
            Assert.IsTrue(client.HeldOf(Host).IsEmpty);
        }

        [Test]
        public void SetHeldEmptyClearsTrail()
        {
            var state = NewState();
            Hold(state, Host, CarryItem.Bun, 1, ItemSpot.Storage);
            state.SetHeld(Host, ItemStack.Empty, new[] { ItemSpot.Pass0 });

            Assert.IsTrue(state.HeldOf(Host).IsEmpty);
            Assert.AreEqual(0, state.TrailOf(Host).Length);
        }

        [Test]
        public void StorageGivesAndTakesBack()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            rules.SetStorageItems(new[] { CarryItem.Bun });

            Assert.IsTrue(rules.UseStorage(Client, CarryItem.Bun).Accepted);
            Assert.AreEqual(new ItemStack(CarryItem.Bun, 1), state.HeldOf(Client));
            CollectionAssert.AreEqual(new[] { ItemSpot.Storage }, state.TrailOf(Client));

            Assert.IsTrue(rules.UseStorage(Client, CarryItem.Bun).Accepted);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);

            Assert.AreEqual(KitchenRules.NotInStorageReason, rules.UseStorage(Client, CarryItem.Veggie).Reason);
            Hold(state, Client, CarryItem.Meat);
            Assert.AreEqual("HANDS FULL", rules.UseStorage(Client, CarryItem.Bun).Reason);
            Assert.AreEqual(CarryItem.Meat, state.HeldOf(Client).Item);
        }

        [Test]
        public void StationNeedsItemInHand()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

            var outcome = rules.Interact(Client, StationId.Bun);
            Assert.IsFalse(outcome.Accepted);
            Assert.AreEqual("NEED A BUN - PRESS E AT BUN STORAGE", outcome.Reason);
            Assert.IsFalse(state.Orders[0].IsClaimed(OrderStep.Bun));
        }

        [Test]
        public void SessionConsumesHand()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

            var bun = Open(rules, state, Client, StationId.Bun);
            Assert.IsTrue(bun.Accepted);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
            rules.Complete(Client, bun.SessionId, 3, 0);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
        }

        [Test]
        public void LeaveReturnsConsumedItem()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            Hold(state, Client, CarryItem.Veggie, 1, ItemSpot.Storage);

            var prep = rules.Interact(Client, StationId.Prep);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
            rules.Leave(Client, prep.SessionId, 0);

            Assert.AreEqual(new ItemStack(CarryItem.Veggie, 1), state.HeldOf(Client));
            CollectionAssert.AreEqual(new[] { ItemSpot.Storage }, state.TrailOf(Client));
        }

        [Test]
        public void DishTakesCarriedPlatesAndReturnsUnwashed()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            Hold(state, Client, CarryItem.DirtyPlate, 3, ItemSpot.PlateReturn);

            var dish = rules.Interact(Client, StationId.Dish);
            Assert.AreEqual(3, dish.Amount);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
            rules.Leave(Client, dish.SessionId, 1);

            Assert.AreEqual(new ItemStack(CarryItem.CleanPlate, 1), state.OutputStack(StationId.Dish));
            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 2), state.HeldOf(Client));
            CollectionAssert.AreEqual(new[] { ItemSpot.PlateReturn }, state.TrailOf(Client));
        }

        [Test]
        public void DishCannotWashMoreThanCarried()
        {
            var state = NewState();
            var rules = new KitchenRules(state);

            var dish = Open(rules, state, Host, StationId.Dish, count: 2);
            rules.Complete(Host, dish.SessionId, 3, 9);

            Assert.AreEqual(new ItemStack(CarryItem.CleanPlate, 2), state.OutputStack(StationId.Dish));
            Assert.IsTrue(state.HeldOf(Host).IsEmpty);
        }

        [Test]
        public void HandIsLockedDuringSession()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            rules.SetStorageItems(new[] { CarryItem.Veggie });
            AddOrder(state, 0);
            state.TryPlaceOnPass(0, CarryItem.Meat);

            Assert.IsTrue(Open(rules, state, Client, StationId.Bun).Accepted);
            Assert.AreEqual(KitchenRules.BusyReason, rules.UseStorage(Client, CarryItem.Veggie).Reason);
            Assert.AreEqual(KitchenRules.BusyReason, rules.UseSpot(Client, ItemSpot.Pass0).Reason);
            Assert.AreEqual(KitchenRules.BusyReason, rules.Interact(Client, StationId.Stack).Reason);
            Assert.AreEqual(CarryItem.Meat, state.PassItem(0));
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
        }

        [Test]
        public void ServeEmptiesHand()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            TakeAndFinishBunPatty(rules, state);
            var stack = rules.Interact(Host, StationId.Stack);
            rules.Complete(Host, stack.SessionId, 3, 0);

            Assert.IsTrue(Open(rules, state, Client, StationId.Serve).Accepted);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
        }

        [Test]
        public void PutBackWithoutTrailDropsItem()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            Hold(state, Client, CarryItem.Meat);

            Assert.IsTrue(rules.ReturnItem(Client).Accepted);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
            Assert.AreEqual(CarryItem.None, state.PassItem(0));
        }

        [Test]
        public void ItemRequestRoundTrip()
        {
            byte[] packet = NetMessages.ItemRequest(7, ItemRequestMode.Storage, ItemSpot.Storage, CarryItem.Veggie);

            using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(packet)))
            {
                Assert.AreEqual(NetMessageType.ItemRequest, (NetMessageType)r.ReadByte());
                Assert.AreEqual(7, r.ReadInt32());
                Assert.AreEqual(ItemRequestMode.Storage, (ItemRequestMode)r.ReadByte());
                Assert.AreEqual(ItemSpot.Storage, (ItemSpot)r.ReadByte());
                Assert.AreEqual(CarryItem.Veggie, NetMessages.ReadCarryItem(r));
                Assert.AreEqual(r.BaseStream.Length, r.BaseStream.Position, "요청에 손의 물건이 실려 있으면 안 된다");
            }
        }

        // --- 플레이어가 나갔다 다시 들어오는 경우 ---

        // 나간 플레이어의 쌓기는 선점이 풀리고 접시와 쌓기대가 돌아와, 남은 사람이 이어서 할 수 있어야 한다.
        [Test]
        public void AbandonReleasesStackClaimForOtherPlayer()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);
            TakeAndFinishBunPatty(rules, state);
            int plates = state.CleanPlates;

            Assert.IsTrue(rules.Interact(Client, StationId.Stack).Accepted);
            Assert.AreEqual(1, rules.AbandonSessions(Client));

            Assert.AreEqual(plates, state.CleanPlates);
            Assert.IsTrue(state.TrayFull);
            Assert.IsTrue(rules.Interact(Host, StationId.Stack).Accepted);
        }

        // 설거지통 점유가 풀리고, 닦지 않은 접시는 나간 플레이어의 손에 돌아온다 (재접속 때 스냅샷으로 받는다).
        [Test]
        public void AbandonFreesSinkAndReturnsPlates()
        {
            var state = NewState();
            var rules = new KitchenRules(state);

            Assert.IsTrue(Open(rules, state, Client, StationId.Dish, count: 2).Accepted);
            Assert.IsFalse(Open(rules, state, Host, StationId.Dish).Accepted);

            Assert.AreEqual(1, rules.AbandonSessions(Client));
            Assert.AreEqual(CarryItem.None, state.OutputOf(StationId.Dish));   // 진행도 없이 닫혀 닦은 접시가 생기지 않는다
            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 2), state.HeldOf(Client));
            Assert.IsTrue(Open(rules, state, Host, StationId.Dish).Accepted);
        }

        // 번 선점이 풀려 같은 주문의 번을 다시 할 수 있고, 들고 왔던 번은 나간 플레이어의 손에 돌아온다.
        [Test]
        public void AbandonReturnsItemToHand()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            AddOrder(state, 0);

            Assert.IsTrue(Open(rules, state, Client, StationId.Bun).Accepted);
            Assert.AreEqual(1, rules.AbandonSessions(Client));

            Assert.AreEqual(new ItemStack(CarryItem.Bun, 1), state.HeldOf(Client));
            Assert.IsTrue(Open(rules, state, Host, StationId.Bun).Accepted);
        }

        // 다른 플레이어의 세션은 건드리지 않는다.
        [Test]
        public void AbandonKeepsOtherPlayersSessions()
        {
            var state = NewState();
            var rules = new KitchenRules(state);
            var sink = Open(rules, state, Host, StationId.Dish, count: 2);

            Assert.AreEqual(0, rules.AbandonSessions(Client));
            Assert.IsNotNull(rules.Complete(Host, sink.SessionId, 3, 2));
        }

        [Test]
        public void MatchStartRoundTrip()
        {
            var sent = new MatchStartMessage
            {
                TimeLeft = 42.5f, X = 1.5f, Y = -2f, HostX = -4f, HostY = 0.25f,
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
                Assert.IsTrue(got.Rejoin);
            }
        }
    }
}
