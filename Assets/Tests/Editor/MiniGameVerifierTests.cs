using System.IO;
using BurgerCoop.Core;
using BurgerCoop.Kitchen;
using BurgerCoop.MiniGames;
using BurgerCoop.Network;
using NUnit.Framework;

namespace BurgerCoop.Tests
{
    // 호스트가 비호스트의 미니게임 결과를 입력 기록으로 다시 계산하는지 확인한다.
    public class MiniGameVerifierTests
    {
        private const int Host = 0;
        private const int Client = 1;

        // 번: 기본 에셋과 같은 값
        private const float BunSpeed = 1.7f;
        private const float BunLimit = 10f;
        private const float Tolerance = 0.002f;

        // 패티
        private const float PattySpeed = 280f;
        private const float PattyMultiplier = 1.3f;

        // 설거지
        private const float WorkPerPlate = 2550f;
        private const float MaxStep = 120f;
        private const float MaxFps = 300f;

        // 손질
        private const int ChopsPerServing = 8;
        private const float MinChopInterval = 0.03f;

        private const float BaseOverhead = 6f;
        private const float OverheadPerRound = 2.5f;

        private static readonly IngredientType[] SlotTypes =
            { IngredientType.Patty, IngredientType.Lettuce, IngredientType.Cheese, IngredientType.TopBun };
        private static readonly int[] SlotMaxUses = { 1, 1, 1, 0 };

        private static MiniGameVerifierSet NewSet() =>
            new MiniGameVerifierSet(new TimeWindow(BaseOverhead, OverheadPerRound))
                .Add(MiniGameType.Bun, new BunVerifier(BunSpeed, 0.04f, 0.10f, 0.20f, BunLimit, Tolerance))
                .Add(MiniGameType.Patty, new PattyVerifier(PattySpeed, PattyMultiplier, 22f, 7f, 100f, 10f, Tolerance))
                .Add(MiniGameType.Stack, new StackVerifier(25f, 0, 1, 2, SlotTypes, SlotMaxUses))
                .Add(MiniGameType.Dish, new DishVerifier(WorkPerPlate, MaxStep, MaxFps, KitchenRules.MaxPlatesPerWash))
                .Add(MiniGameType.Prep, new PrepVerifier(ChopsPerServing, MinChopInterval));

        private static BunGaugeLogic NewBunLogic() => new BunGaugeLogic(BunSpeed, 0.04f, 0.10f, 0.20f, BunLimit);

        private static PattyGrillLogic NewPattyLogic(int rounds, int seed) =>
            new PattyGrillLogic(rounds, PattySpeed, PattyMultiplier, 22f, 7f, 100f, 10f, seed);

        // amount: 손질은 다질 인분 수, 설거지는 호스트가 손에서 가져간 접시 수
        private static VerifyContext Context(double elapsed, int stars, int value = 0, int amount = 1) =>
            new VerifyContext { Elapsed = elapsed, ClaimedStars = stars, ClaimedValue = value, Amount = amount };

        // --- 번 ---

        [Test]
        public void BunHonestPressIsAccepted()
        {
            float t = HonestLogs.BunCenterTime(BunSpeed);
            var result = NewSet().Verify(MiniGameType.Bun, HonestLogs.Bun(t), Context(t + 2.0, 3));
            Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, result.Reason);
            Assert.AreEqual(3, result.Stars);
        }

        [Test]
        public void BunFrameByFramePlayMatchesHostReplay()
        {
            // 클라이언트는 프레임마다, 호스트는 한 번에 Tick한다. 여러 시각에서 별이 같아야 한다.
            for (float target = 0.05f; target < 3f; target += 0.037f)
            {
                var log = HonestLogs.BunByFrames(NewBunLogic(), target, out int stars);
                var result = NewSet().Verify(MiniGameType.Bun, log, Context(log.PressTime + 2.0, stars));
                Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, $"t={log.PressTime} {result.Reason}");
            }
        }

        [Test]
        public void BunInflatedStarsAreCorrected()
        {
            float oneStar = 0.35f / BunSpeed;   // 중심에서 0.15 떨어짐 -> 1별
            var result = NewSet().Verify(MiniGameType.Bun, HonestLogs.Bun(oneStar), Context(oneStar + 2.0, 3));
            Assert.AreEqual(VerifyVerdict.Corrected, result.Verdict);
            Assert.AreEqual(1, result.Stars);
        }

        [Test]
        public void BunPressLaterThanSessionIsRejected()
        {
            var result = NewSet().Verify(MiniGameType.Bun, HonestLogs.Bun(5f), Context(2.0, 3));
            Assert.AreEqual(VerifyVerdict.Rejected, result.Verdict);
        }

        [Test]
        public void BunResultLongAfterPressIsRejected()
        {
            float t = HonestLogs.BunCenterTime(BunSpeed);
            // 번은 1라운드라 여유는 기본값 + 라운드당 값 1번이다
            var result = NewSet().Verify(MiniGameType.Bun, HonestLogs.Bun(t), Context(t + BaseOverhead + OverheadPerRound + 1.0, 3));
            Assert.AreEqual(VerifyVerdict.Rejected, result.Verdict);
        }

        [Test]
        public void BunBrokenTimesAreRejected()
        {
            var set = NewSet();
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Bun, HonestLogs.Bun(float.NaN), Context(3.0, 3)).Verdict);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Bun, HonestLogs.Bun(-0.5f), Context(3.0, 3)).Verdict);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Bun, HonestLogs.Bun(BunLimit + 1f), Context(20.0, 3)).Verdict);
        }

        [Test]
        public void BunTimeoutCountsAsZeroStars()
        {
            var result = NewSet().Verify(MiniGameType.Bun, HonestLogs.Bun(MiniGameLog.NoPress), Context(BunLimit + 2.0, 0));
            Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, result.Reason);
            Assert.AreEqual(0, result.Stars);
        }

        [Test]
        public void MissingOrWrongLogIsRejected()
        {
            var set = NewSet();
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Bun, null, Context(3.0, 3)).Verdict);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Bun, HonestLogs.Prep(8, 0.1f), Context(3.0, 3)).Verdict);
        }

        // --- 화면 알림 분류 ---

        [Test]
        public void FaultSeparatesTimingBrokenLogAndTampering()
        {
            var set = NewSet();
            float t = HonestLogs.BunCenterTime(BunSpeed);
            float oneStar = 0.35f / BunSpeed;

            Assert.AreEqual(VerifyFault.None, set.Verify(MiniGameType.Bun, HonestLogs.Bun(t), Context(t + 2.0, 3)).Fault);
            // 시간이 맞지 않음
            Assert.AreEqual(VerifyFault.Timing, set.Verify(MiniGameType.Bun, HonestLogs.Bun(5f), Context(2.0, 3)).Fault);
            Assert.AreEqual(VerifyFault.Timing,
                set.Verify(MiniGameType.Bun, HonestLogs.Bun(t), Context(t + BaseOverhead + OverheadPerRound + 1.0, 3)).Fault);
            // 기록이 없거나 깨짐
            Assert.AreEqual(VerifyFault.BrokenLog, set.Verify(MiniGameType.Bun, null, Context(3.0, 3)).Fault);
            Assert.AreEqual(VerifyFault.BrokenLog, set.Verify(MiniGameType.Bun, HonestLogs.Prep(8, 0.1f), Context(3.0, 3)).Fault);
            var broken = HonestLogs.Dish(2, (25, 2600f));
            broken.Distances.Add(1f);   // 프레임 수와 거리 수가 어긋남
            Assert.AreEqual(VerifyFault.BrokenLog, set.Verify(MiniGameType.Dish, broken, Context(2.0, 0, 2, amount: 2)).Fault);
            // 불가능한 값, 부풀린 주장
            Assert.AreEqual(VerifyFault.Tampered, set.Verify(MiniGameType.Bun, HonestLogs.Bun(-0.5f), Context(3.0, 3)).Fault);
            Assert.AreEqual(VerifyFault.Tampered,
                set.Verify(MiniGameType.Prep, HonestLogs.Prep(ChopsPerServing, 0.01f), Context(3.0, 0, 1)).Fault);
            Assert.AreEqual(VerifyFault.Tampered, set.Verify(MiniGameType.Bun, HonestLogs.Bun(oneStar), Context(oneStar + 2.0, 3)).Fault);
        }

        // --- 패티 ---

        [Test]
        public void PattyHonestPlayIsAccepted()
        {
            const int seed = 4242;
            var log = HonestLogs.PattyCenters(NewPattyLogic(3, seed), out int stars);
            var context = Context(5.0 + 3 * OverheadPerRound, stars);
            context.PattyRounds = 3;
            context.Seed = seed;

            var result = NewSet().Verify(MiniGameType.Patty, log, context);
            Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, result.Reason);
            Assert.AreEqual(3, result.Stars);
        }

        [Test]
        public void PattyEarlyPressesClaimedAsPerfectAreCorrected()
        {
            var context = Context(3.0, 3);
            context.PattyRounds = 2;
            context.Seed = 7;
            // 0.1초면 바늘이 30도도 안 돌아 성공 구간(100도 이후) 앞이다 -> 설익음
            var result = NewSet().Verify(MiniGameType.Patty, HonestLogs.Patty(0.1f, 0.1f), context);
            Assert.AreEqual(VerifyVerdict.Corrected, result.Verdict);
            Assert.AreEqual(0, result.Stars);
        }

        [Test]
        public void PattyWrongRoundCountOrImpossibleTimeIsRejected()
        {
            var context = Context(3.0, 3);
            context.PattyRounds = 2;
            var set = NewSet();
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Patty, HonestLogs.Patty(0.5f), context).Verdict);
            // 한 바퀴(360 / 280 = 1.29초)보다 늦게 누를 수 없다
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Patty, HonestLogs.Patty(2f, 0.5f), context).Verdict);
        }

        [Test]
        public void PattySeedFromHostDecidesTheZone()
        {
            // 클라이언트가 다른 시드의 구간에 맞춰 눌렀다면 호스트 시드로는 결과가 달라질 수 있다. 어떤 경우든 호스트 계산값을 쓴다.
            var log = HonestLogs.PattyCenters(NewPattyLogic(3, 1), out _);
            var context = Context(5.0 + 3 * OverheadPerRound, 3);
            context.PattyRounds = 3;
            context.Seed = 99999;

            var replay = NewPattyLogic(3, 99999);
            for (int i = 0; i < 3; i++)
            {
                replay.BeginRound();
                replay.Tick(log.PressTimes[i]);
                replay.Press();
            }
            var result = NewSet().Verify(MiniGameType.Patty, log, context);
            Assert.AreEqual(replay.Stars, result.Stars);
        }

        // --- 쌓기 ---

        private static VerifyContext StackContext(int stars)
        {
            var context = Context(5.0, stars);
            context.Recipe = HonestLogs.Recipe(IngredientType.Patty, IngredientType.Lettuce);
            return context;
        }

        [Test]
        public void StackHonestBurgerIsAccepted()
        {
            var log = HonestLogs.Stack(0.5f, IngredientType.Patty, IngredientType.Lettuce, IngredientType.TopBun);
            var result = NewSet().Verify(MiniGameType.Stack, log, StackContext(3));
            Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, result.Reason);
        }

        [Test]
        public void StackWrongBurgerClaimedPerfectIsCorrected()
        {
            var log = HonestLogs.Stack(0.5f, IngredientType.Cheese, IngredientType.TopBun);   // 편집거리 2 -> 1별
            var result = NewSet().Verify(MiniGameType.Stack, log, StackContext(3));
            Assert.AreEqual(VerifyVerdict.Corrected, result.Verdict);
            Assert.AreEqual(1, result.Stars);
        }

        [Test]
        public void StackImpossibleLogsAreRejected()
        {
            var set = NewSet();
            // 다 쓴 재료를 또 씀
            var twice = HonestLogs.Stack(0.5f, IngredientType.Patty, IngredientType.Patty, IngredientType.TopBun);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Stack, twice, StackContext(3)).Verdict);
            // 덮지도, 시간이 다 되지도, 재료가 바닥나지도 않았는데 끝남
            var unfinished = HonestLogs.Stack(0.5f, IngredientType.Patty, IngredientType.Lettuce);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Stack, unfinished, StackContext(3)).Verdict);
            // 덮은 뒤에 더 쌓음
            var after = HonestLogs.Stack(0.5f, IngredientType.Patty, IngredientType.TopBun, IngredientType.Lettuce);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Stack, after, StackContext(3)).Verdict);
            // 슬롯에 없는 재료
            var unknown = HonestLogs.Stack(0.5f, IngredientType.Onion, IngredientType.TopBun);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Stack, unknown, StackContext(3)).Verdict);
        }

        [Test]
        public void StackTimeoutPlaysFullTimeLimit()
        {
            var log = HonestLogs.Stack(0.5f, IngredientType.Patty);
            log.TimedOut = true;
            var context = StackContext(2);   // [패티] vs [패티, 양상추]: 편집거리 1 -> 2별
            context.Elapsed = 25.0 + 2.0;
            var result = NewSet().Verify(MiniGameType.Stack, log, context);
            Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, result.Reason);
            Assert.AreEqual(25f, result.PlaySeconds, 0.001f);
        }

        // --- 설거지 ---

        [Test]
        public void DishHonestScrubIsAccepted()
        {
            var log = HonestLogs.DishFull(2, WorkPerPlate, MaxStep);
            var result = NewSet().Verify(MiniGameType.Dish, log, Context(log.PlaySeconds + 2.0, 0, 2, amount: 2));
            Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, result.Reason);
            Assert.AreEqual(2, result.Value);
        }

        [Test]
        public void DishClaimingMorePlatesIsCorrected()
        {
            var log = HonestLogs.Dish(2, (25, 2600f));   // 접시 1장 몫(2550)만 닦음
            var result = NewSet().Verify(MiniGameType.Dish, log, Context(2.0, 0, 2, amount: 2));
            Assert.AreEqual(VerifyVerdict.Corrected, result.Verdict);
            Assert.AreEqual(1, result.Value);
        }

        [Test]
        public void DishImpossibleScrubIsRejected()
        {
            var set = NewSet();
            var tooFast = HonestLogs.Dish(2, (5, 5100f));      // 5프레임 x 120 = 600까지만 가능
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Dish, tooFast, Context(2.0, 0, 2, amount: 2)).Verdict);
            var tooManyFrames = HonestLogs.Dish(2, (100, 5100f));   // 0.1초에 100프레임 = 1000 FPS
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Dish, tooManyFrames, Context(2.0, 0, 2, amount: 2)).Verdict);
        }

        // --- 손질 ---

        [Test]
        public void PrepHonestChopsAreAccepted()
        {
            var result = NewSet().Verify(MiniGameType.Prep, HonestLogs.Prep(ChopsPerServing, 0.1f), Context(3.0, 0, 1));
            Assert.AreEqual(VerifyVerdict.Accepted, result.Verdict, result.Reason);
        }

        [Test]
        public void PrepImpossibleChopsAreRejected()
        {
            var set = NewSet();
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Prep, HonestLogs.Prep(ChopsPerServing, 0.01f), Context(3.0, 0, 1)).Verdict);
            Assert.AreEqual(VerifyVerdict.Rejected, set.Verify(MiniGameType.Prep, HonestLogs.Prep(ChopsPerServing - 1, 0.1f), Context(3.0, 0, 1)).Verdict);
        }

        // --- 규칙 연결 ---

        private static RecipeInfo Recipe(PattyDoneness doneness = PattyDoneness.Medium) =>
            new RecipeInfo("R", new[] { IngredientType.Patty, IngredientType.Lettuce }, new[] { 1, 2, 3, 4, 5 }, doneness, 0);

        private class FakeClock
        {
            public double Now;
        }

        // 손의 물건은 호스트 상태가 원본이다. 장소에 필요한 물건을 쥐여 주고 상호작용한다.
        private static InteractOutcome Open(KitchenRules rules, KitchenState state, int player, StationId station, CarryItem item, int count = 1)
        {
            state.SetHeld(player, new ItemStack(item, count), null);
            return rules.Interact(player, station);
        }

        private static KitchenRules NewRules(KitchenState state, FakeClock clock)
        {
            var rules = new KitchenRules(state);
            rules.EnableVerification(NewSet(), () => clock.Now);
            return rules;
        }

        [Test]
        public void RulesApplyCorrectedStars()
        {
            var state = new KitchenState(4, PricingRules.Default);
            state.TryAddOrder(Recipe(), out Order order);
            var clock = new FakeClock();
            var rules = NewRules(state, clock);

            var bun = Open(rules, state, Client, StationId.Bun, CarryItem.Bun);
            clock.Now = 2.0;
            var report = rules.CompleteVerified(Client, bun.SessionId, 3, 0, HonestLogs.Bun(0.35f / BunSpeed));

            Assert.AreEqual(VerifyVerdict.Corrected, report.Check.Verdict);
            StringAssert.StartsWith("RESULT CORRECTED", report.Text);
            Assert.AreEqual(AlertKind.AbnormalAccess, report.Alert);
            Assert.AreEqual(1, order.StarsOf(OrderStep.Bun));
        }

        [Test]
        public void RulesRejectImpossibleResultAndReleaseClaim()
        {
            var state = new KitchenState(4, PricingRules.Default);
            state.TryAddOrder(Recipe(), out Order order);
            var clock = new FakeClock();
            var rules = NewRules(state, clock);

            var bun = Open(rules, state, Client, StationId.Bun, CarryItem.Bun);
            clock.Now = 1.0;
            var report = rules.CompleteVerified(Client, bun.SessionId, 3, 0, HonestLogs.Bun(5f));   // 1초 만에 5초 플레이

            Assert.AreEqual(VerifyVerdict.Rejected, report.Check.Verdict);
            StringAssert.StartsWith("RESULT REJECTED", report.Text);
            Assert.AreEqual(AlertKind.MiniGameError, report.Alert, "시간이 맞지 않는 거부는 미니게임 오류로 알린다");
            Assert.IsFalse(order.IsDone(OrderStep.Bun));
            Assert.IsTrue(Open(rules, state, Host, StationId.Bun, CarryItem.Bun).Accepted, "거부되면 선점이 풀려 다른 사람이 할 수 있어야 한다");
        }

        [Test]
        public void RulesIgnoreOtherPlayersSessionAndDoubleSubmit()
        {
            var state = new KitchenState(4, PricingRules.Default);
            state.TryAddOrder(Recipe(), out Order order);
            var clock = new FakeClock();
            var rules = NewRules(state, clock);

            var bun = Open(rules, state, Client, StationId.Bun, CarryItem.Bun);
            clock.Now = 2.0;
            var log = HonestLogs.Bun(HonestLogs.BunCenterTime(BunSpeed));
            Assert.IsNull(rules.CompleteVerified(Host, bun.SessionId, 3, 0, log).Text, "세션 주인이 아니면 무시한다");

            var first = rules.CompleteVerified(Client, bun.SessionId, 3, 0, log);
            Assert.AreEqual(VerifyVerdict.Accepted, first.Check.Verdict, first.Detail);
            Assert.IsNull(first.Alert);
            Assert.AreEqual(3, order.StarsOf(OrderStep.Bun));
            Assert.IsNull(rules.CompleteVerified(Client, bun.SessionId, 3, 0, log).Text, "두 번 보낸 결과는 무시한다");
        }

        [Test]
        public void RulesVerifyPattyWithTheSeedTheyChose()
        {
            var state = new KitchenState(4, PricingRules.Default);
            state.TryAddOrder(Recipe(PattyDoneness.WellDone), out Order order);
            var clock = new FakeClock();
            var rules = NewRules(state, clock);

            var patty = Open(rules, state, Client, StationId.Patty, CarryItem.Meat);
            Assert.AreNotEqual(0, patty.Seed, "패티 세션은 호스트가 시드를 정해 보낸다");
            var log = HonestLogs.PattyCenters(NewPattyLogic(3, patty.Seed), out int stars);
            clock.Now = 10.0;
            var report = rules.CompleteVerified(Client, patty.SessionId, stars, 0, log);

            Assert.AreEqual(VerifyVerdict.Accepted, report.Check.Verdict, report.Detail);
            Assert.AreEqual(3, order.StarsOf(OrderStep.Patty));
        }

        [Test]
        public void RulesCorrectDishLeaveToScrubbedPlates()
        {
            var state = new KitchenState(4, PricingRules.Default);
            var clock = new FakeClock();
            var rules = NewRules(state, clock);

            var dish = Open(rules, state, Client, StationId.Dish, CarryItem.DirtyPlate, 3);
            clock.Now = 2.0;
            var report = rules.LeaveVerified(Client, dish.SessionId, 3, HonestLogs.Dish(3, (25, 2600f)));

            Assert.AreEqual(VerifyVerdict.Corrected, report.Check.Verdict, report.Detail);
            Assert.AreEqual(1, state.OutputStack(StationId.Dish).Count);
        }

        // 손에서 가져간 접시 수와 다른 기록은 접시를 만들어 내려는 것이다.
        [Test]
        public void DishLogWithOtherPlateCountIsRejected()
        {
            var log = HonestLogs.DishFull(3, WorkPerPlate, MaxStep);
            var result = NewSet().Verify(MiniGameType.Dish, log, Context(log.PlaySeconds + 2.0, 0, 3, amount: 2));
            Assert.AreEqual(VerifyVerdict.Rejected, result.Verdict);
        }

        // 설거지 결과가 거부되어도 닦지 못한 접시는 손에 돌아온다. 접시 수는 호스트가 정했으므로 새로 생기지 않는다.
        [Test]
        public void RejectedDishReturnsPlates()
        {
            var state = new KitchenState(4, PricingRules.Default);
            var clock = new FakeClock();
            var rules = NewRules(state, clock);

            var dish = Open(rules, state, Client, StationId.Dish, CarryItem.DirtyPlate, 3);
            clock.Now = 2.0;
            var report = rules.CompleteVerified(Client, dish.SessionId, 3, 3, HonestLogs.Dish(3, (5, 5100f)));

            Assert.AreEqual(VerifyVerdict.Rejected, report.Check.Verdict, report.Detail);
            Assert.AreEqual(CarryItem.None, state.OutputOf(StationId.Dish));
            Assert.AreEqual(new ItemStack(CarryItem.DirtyPlate, 3), state.HeldOf(Client));
        }

        // 번, 패티, 손질의 결과가 거부되면 재료는 돌려주지 않는다 (지금과 같다).
        [Test]
        public void RejectedBunKeepsHandEmpty()
        {
            var state = new KitchenState(4, PricingRules.Default);
            state.TryAddOrder(Recipe(), out _);
            var clock = new FakeClock();
            var rules = NewRules(state, clock);

            var bun = Open(rules, state, Client, StationId.Bun, CarryItem.Bun);
            clock.Now = 1.0;
            var report = rules.CompleteVerified(Client, bun.SessionId, 3, 0, HonestLogs.Bun(5f));

            Assert.AreEqual(VerifyVerdict.Rejected, report.Check.Verdict);
            Assert.IsTrue(state.HeldOf(Client).IsEmpty);
        }

        [Test]
        public void RulesWithoutVerifiersTrustTheClaim()
        {
            var state = new KitchenState(4, PricingRules.Default);
            state.TryAddOrder(Recipe(), out Order order);
            var rules = new KitchenRules(state);

            var bun = Open(rules, state, Client, StationId.Bun, CarryItem.Bun);
            var report = rules.CompleteVerified(Client, bun.SessionId, 3, 0, null);
            Assert.IsFalse(report.Verified);
            Assert.AreEqual(3, order.StarsOf(OrderStep.Bun));
        }

        // --- 직렬화 ---

        private static MiniGameLog RoundTrip(MiniGameLog log)
        {
            byte[] bytes = NetMessages.MiniGameDone(7, 3, 0, log);
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                Assert.AreEqual(NetMessageType.MiniGameDone, (NetMessageType)r.ReadByte());
                Assert.AreEqual(7, r.ReadInt32());
                Assert.AreEqual(3, r.ReadInt32());
                Assert.AreEqual(0, r.ReadInt32());
                return MiniGameLogCodec.TryRead(r);
            }
        }

        [Test]
        public void LogsSurviveTheWire()
        {
            Assert.AreEqual(1.25f, ((BunLog)RoundTrip(HonestLogs.Bun(1.25f))).PressTime);
            CollectionAssert.AreEqual(new[] { 0.5f, MiniGameLog.NoPress }, ((PattyLog)RoundTrip(HonestLogs.Patty(0.5f, MiniGameLog.NoPress))).PressTimes);

            var stack = HonestLogs.Stack(0.5f, IngredientType.Patty, IngredientType.TopBun);
            var stackBack = (StackLog)RoundTrip(stack);
            Assert.AreEqual(2, stackBack.Pushes.Count);
            Assert.AreEqual(IngredientType.TopBun, stackBack.Pushes[1].Type);

            var dish = HonestLogs.DishFull(2, WorkPerPlate, MaxStep);
            var dishBack = (DishLog)RoundTrip(dish);
            Assert.AreEqual(dish.Plates, dishBack.Plates);
            CollectionAssert.AreEqual(dish.Frames, dishBack.Frames);
            CollectionAssert.AreEqual(dish.Distances, dishBack.Distances);

            Assert.AreEqual(ChopsPerServing, ((PrepLog)RoundTrip(HonestLogs.Prep(ChopsPerServing, 0.1f))).PressTimes.Count);
            Assert.IsNull(RoundTrip(null));
        }

        [Test]
        public void OverlongLogIsDroppedButMessageStillReads()
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write((byte)MiniGameType.Prep);
                w.Write((ushort)(MiniGameLogCodec.MaxChops + 1));
                w.Flush();
                stream.Position = 0;
                using (var r = new BinaryReader(stream))
                    Assert.IsNull(MiniGameLogCodec.TryRead(r));
            }

            // 잘린 기록도 null로 읽혀, 호스트가 결과를 거부하고 세션을 닫을 수 있다
            byte[] bytes = NetMessages.MiniGameDone(7, 3, 0, HonestLogs.Prep(ChopsPerServing, 0.1f));
            using (var r = new BinaryReader(new MemoryStream(bytes, 0, bytes.Length - 3)))
            {
                r.ReadByte();
                r.ReadInt32();
                r.ReadInt32();
                r.ReadInt32();
                Assert.IsNull(MiniGameLogCodec.TryRead(r));
            }
        }

        [Test]
        public void InteractResponseCarriesSeed()
        {
            byte[] bytes = NetMessages.InteractResponse(5, new InteractOutcome { Accepted = true, SessionId = 3, Seed = 123456 });
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                r.ReadByte();
                Assert.AreEqual(5, r.ReadInt32());
                Assert.AreEqual(123456, NetMessages.ReadInteractOutcome(r).Seed);
            }
        }

        [Test]
        public void AlertRoundTripsAndUnknownKindIsIgnored()
        {
            using (var r = new BinaryReader(new MemoryStream(NetMessages.Alert(AlertKind.AbnormalAccess))))
            {
                Assert.AreEqual((byte)NetMessageType.Alert, r.ReadByte());
                Assert.IsTrue(NetMessages.TryReadAlert(r, out AlertKind kind));
                Assert.AreEqual(AlertKind.AbnormalAccess, kind);
            }
            using (var r = new BinaryReader(new MemoryStream(new byte[] { (byte)NetMessageType.Alert, 200 })))
            {
                r.ReadByte();
                Assert.IsFalse(NetMessages.TryReadAlert(r, out _));
            }
        }
    }
}
