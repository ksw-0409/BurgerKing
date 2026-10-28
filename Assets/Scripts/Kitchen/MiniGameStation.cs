using BurgerCoop.Core;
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
            var state = Game.State;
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
                case Kind.Bun: RunStep(player, OrderStep.Bun, Game.BunPrefab, PlayerActivity.PlayingBun, null); break;
                case Kind.Patty:
                    RunStep(player, OrderStep.Patty, Game.PattyPrefab, PlayerActivity.PlayingPatty,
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
            if (Game.State.TryClaim(step, out Order order) != ClaimResult.Ok) return;

            Action<IMiniGame> configureGame = configure == null ? null : g => configure(g, order);
            bool started = Game.Session.Begin(prefab, player, activity, configureGame, result =>
            {
                Game.SetSideOrder(null);
                Game.State.CompleteStep(order, step, result.stars);
                Game.Notify($"#{order.Id} {step.ToString().ToUpper()}  {result.stars}/3 STARS");
            });

            if (started) Game.SetSideOrder(order);   // 번/패티는 몇 번 주문인지만 띄워 둔다
            else Game.State.ReleaseClaim(order, step);
        }

        // 쌓기: 깨끗한 접시 1장과 함께 선점하고, 그 주문의 레시피로 미니게임을 연다.
        private void RunStack(PlayerAvatar player)
        {
            var claim = Game.State.TryClaim(OrderStep.Stack, out Order order);
            if (claim == ClaimResult.NoCleanPlate) { Game.Notify("NO CLEAN PLATE - WASH DISHES"); return; }
            if (claim == ClaimResult.NoPrep) { Game.Notify("NO PREPPED VEGGIES - CHOP FIRST"); return; }
            if (claim != ClaimResult.Ok) return;

            bool started = Game.Session.Begin(Game.StackPrefab, player, PlayerActivity.PlayingStack,
                configure: g => ((StackMiniGame)g).SetRecipe(new List<IngredientType>(order.Recipe)),
                onResult: result =>
                {
                    Game.SetSideOrder(null);
                    Game.State.CompleteStep(order, OrderStep.Stack, result.stars);
                    Game.Notify($"#{order.Id} STACK  {result.stars}/3 STARS");
                });

            if (started) Game.SetSideOrder(order, SideOrderStyle.Ticket);   // 쌓기는 오른쪽에 전체 주문서
            else Game.State.ReleaseClaim(order, OrderStep.Stack);
        }

        // 설거지: 더러운 접시 수만큼 연다. 끝까지 닦으면 전부, Esc로 나가면 완전히 닦은 접시만큼만 복구한다.
        private void RunDish(PlayerAvatar player)
        {
            int dirty = Game.State.DirtyPlates;
            if (dirty <= 0) return;

            Game.Session.Begin(Game.DishPrefab, player, PlayerActivity.Washing,
                configure: g => ((DishWashMiniGame)g).SetDirtyPlates(dirty),
                onResult: result =>
                {
                    int recovered = Game.State.RecoverPlates(result.value);
                    Game.Notify($"WASHED {recovered} PLATE(S)");
                },
                onLeave: g =>
                {
                    int cleaned = ((DishWashMiniGame)g).PlatesCleaned;
                    int recovered = Game.State.RecoverPlates(cleaned);
                    Game.Notify(recovered > 0 ? $"WASHED {recovered} PLATE(S), {Game.State.DirtyPlates} LEFT" : "LEFT THE SINK");
                });
        }

        // 재료 손질: 비어 있는 인분 수만큼 다진다. 끝까지 하면 전부, Esc로 나가면 다 다진 인분만큼만 채운다.
        private void RunPrep(PlayerAvatar player)
        {
            int missing = Game.State.PrepMissing;
            if (missing <= 0) return;

            Game.Session.Begin(Game.PrepPrefab, player, PlayerActivity.Chopping,
                configure: g => ((PrepChopMiniGame)g).SetServings(missing),
                onResult: result =>
                {
                    int added = Game.State.AddPrep(result.value);
                    Game.Notify($"CHOPPED {added} SERVING(S)");
                },
                onLeave: g =>
                {
                    int done = ((PrepChopMiniGame)g).ServingsDone;
                    int added = Game.State.AddPrep(done);
                    Game.Notify(added > 0 ? $"CHOPPED {added} SERVING(S)" : "LEFT THE CUTTING BOARD");
                });
        }
    }
}
