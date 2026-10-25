using System;
using System.Collections.Generic;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 2~5) 미니게임을 여는 장소. 종류에 따라 어떤 주문을 선점하고 결과를 어디에 기록할지가 다르다.
    public class MiniGameStation : Station
    {
        public enum Kind { Bun, Patty, Stack, Dish, Prep }

        [SerializeField] private Kind kind;

        public Kind StationKind => kind;

        public override bool CanInteract(PlayerAvatar player, out string reason)
        {
            var state = game.State;
            reason = null;

            switch (kind)
            {
                case Kind.Bun:
                    if (!state.AnyWaiting(OrderStep.Bun)) reason = "NO ORDER NEEDS A BUN";
                    break;
                case Kind.Patty:
                    if (!state.AnyWaiting(OrderStep.Patty)) reason = "NO ORDER NEEDS A PATTY";
                    break;
                case Kind.Stack:
                    if (!state.AnyWaiting(OrderStep.Stack)) reason = "NEED BUN + PATTY FIRST";
                    else if (state.CleanPlates <= 0) reason = "NO CLEAN PLATE - WASH DISHES";
                    else if (state.PrepServings <= 0) reason = "NO PREPPED VEGGIES - CHOP FIRST";
                    break;
                case Kind.Dish:
                    if (state.DirtyPlates <= 0) reason = "NO DIRTY PLATES";
                    break;
                case Kind.Prep:
                    if (state.PrepMissing <= 0) reason = "VEGGIES ARE FULL";
                    break;
            }
            return reason == null;
        }

        public override void Interact(PlayerAvatar player)
        {
            switch (kind)
            {
                case Kind.Bun: RunStep(player, OrderStep.Bun, game.BunPrefab, PlayerActivity.PlayingBun, null); break;
                case Kind.Patty:
                    RunStep(player, OrderStep.Patty, game.PattyPrefab, PlayerActivity.PlayingPatty,
                        (g, order) => ((PattyMiniGame)g).SetDoneness(order.Info.Doneness));   // 레시피 굽기만큼 굽는다
                    break;
                case Kind.Stack: RunStack(player); break;
                case Kind.Dish: RunDish(player); break;
                case Kind.Prep: RunPrep(player); break;
            }
        }

        // 번/패티: 가장 오래 기다린 주문을 선점하고, 끝나면 별을 기록한다. 중간에 나갈 수 없다.
        private void RunStep(PlayerAvatar player, OrderStep step, GameObject prefab, PlayerActivity activity,
                             Action<IMiniGame, Order> configure)
        {
            if (game.State.TryClaim(step, out Order order) != ClaimResult.Ok) return;

            Action<IMiniGame> configureGame = configure == null ? null : g => configure(g, order);
            bool started = game.Session.Begin(prefab, player, activity, configureGame, result =>
            {
                game.SetSideOrder(null);
                game.State.CompleteStep(order, step, result.stars);
                game.Notify($"#{order.Id} {step.ToString().ToUpper()}  {result.stars}/3 STARS");
            });

            if (started) game.SetSideOrder(order);   // 번/패티는 몇 번 주문인지만 띄워 둔다
            else game.State.ReleaseClaim(order, step);
        }

        // 쌓기: 깨끗한 접시 1장과 함께 선점하고, 그 주문의 레시피로 미니게임을 연다.
        private void RunStack(PlayerAvatar player)
        {
            var claim = game.State.TryClaim(OrderStep.Stack, out Order order);
            if (claim == ClaimResult.NoCleanPlate) { game.Notify("NO CLEAN PLATE - WASH DISHES"); return; }
            if (claim == ClaimResult.NoPrep) { game.Notify("NO PREPPED VEGGIES - CHOP FIRST"); return; }
            if (claim != ClaimResult.Ok) return;

            bool started = game.Session.Begin(game.StackPrefab, player, PlayerActivity.PlayingStack,
                configure: g => ((StackMiniGame)g).SetRecipe(new List<IngredientType>(order.Recipe)),
                onResult: result =>
                {
                    game.SetSideOrder(null);
                    game.State.CompleteStep(order, OrderStep.Stack, result.stars);
                    game.Notify($"#{order.Id} STACK  {result.stars}/3 STARS");
                });

            if (started) game.SetSideOrder(order, SideOrderStyle.Ticket);   // 쌓기는 오른쪽에 전체 주문서
            else game.State.ReleaseClaim(order, OrderStep.Stack);
        }

        // 설거지: 더러운 접시 수만큼 연다. 끝까지 닦으면 전부, Esc로 나가면 완전히 닦은 접시만큼만 복구한다.
        private void RunDish(PlayerAvatar player)
        {
            int dirty = game.State.DirtyPlates;
            if (dirty <= 0) return;

            game.Session.Begin(game.DishPrefab, player, PlayerActivity.Washing,
                configure: g => ((DishWashMiniGame)g).SetDirtyPlates(dirty),
                onResult: result =>
                {
                    int recovered = game.State.RecoverPlates(result.value);
                    game.Notify($"WASHED {recovered} PLATE(S)");
                },
                onLeave: g =>
                {
                    int cleaned = ((DishWashMiniGame)g).PlatesCleaned;
                    int recovered = game.State.RecoverPlates(cleaned);
                    game.Notify(recovered > 0 ? $"WASHED {recovered} PLATE(S), {game.State.DirtyPlates} LEFT" : "LEFT THE SINK");
                });
        }

        // 재료 손질: 비어 있는 인분 수만큼 다진다. 끝까지 하면 전부, Esc로 나가면 다 다진 인분만큼만 채운다.
        private void RunPrep(PlayerAvatar player)
        {
            int missing = game.State.PrepMissing;
            if (missing <= 0) return;

            game.Session.Begin(game.PrepPrefab, player, PlayerActivity.Chopping,
                configure: g => ((PrepChopMiniGame)g).SetServings(missing),
                onResult: result =>
                {
                    int added = game.State.AddPrep(result.value);
                    game.Notify($"CHOPPED {added} SERVING(S)");
                },
                onLeave: g =>
                {
                    int done = ((PrepChopMiniGame)g).ServingsDone;
                    int added = game.State.AddPrep(done);
                    game.Notify(added > 0 ? $"CHOPPED {added} SERVING(S)" : "LEFT THE CUTTING BOARD");
                });
        }
    }
}
