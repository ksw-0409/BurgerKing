using BurgerCoop.Core;
using System;
using System.Collections.Generic;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 2~5) 미니게임을 여는 장소. 판정은 내 컴퓨터에서 하고 결과만 Commands로 보낸다.
    public class MiniGameStation : Station
    {
        public enum Kind { Bun, Patty, Stack, Dish, Prep }

        [SerializeField] private Kind kind;

        public Kind StationKind => kind;

        public override StationId Id
        {
            get
            {
                switch (kind)
                {
                    case Kind.Bun: return StationId.Bun;
                    case Kind.Patty: return StationId.Patty;
                    case Kind.Stack: return StationId.Stack;
                    case Kind.Dish: return StationId.Dish;
                    default: return StationId.Prep;
                }
            }
        }

        protected override void OnAccepted(PlayerAvatar player, InteractOutcome outcome)
        {
            switch (kind)
            {
                case Kind.Bun: RunStep(player, outcome, Game.BunPrefab, PlayerActivity.PlayingBun, null); break;
                case Kind.Patty:
                    RunStep(player, outcome, Game.PattyPrefab, PlayerActivity.PlayingPatty,
                        (g, order) => ((PattyMiniGame)g).SetDoneness(order.Info.Doneness));   // 레시피 굽기만큼 굽는다
                    break;
                case Kind.Stack: RunStack(player, outcome); break;
                case Kind.Dish: RunDish(player, outcome); break;
                case Kind.Prep: RunPrep(player, outcome); break;
            }
        }

        // 번/패티: 호스트가 선점해 준 주문으로 연다. 끝나면 별을 보낸다. 중간에 나갈 수 없다.
        private void RunStep(PlayerAvatar player, InteractOutcome outcome, GameObject prefab, PlayerActivity activity,
                             Action<IMiniGame, Order> configure)
        {
            Order order = Game.State.FindOrder(outcome.OrderId);
            if (order == null)
            {
                Game.Commands.SubmitLeave(outcome.SessionId, 0);
                return;
            }

            Action<IMiniGame> configureGame = configure == null ? null : g => configure(g, order);
            bool started = Game.Session.Begin(prefab, player, activity, configureGame, result =>
            {
                Game.SetSideOrder(null);
                Game.Commands.SubmitResult(outcome.SessionId, result);
            });

            if (started) Game.SetSideOrder(order);   // 번/패티는 몇 번 주문인지만 띄워 둔다
            else Game.Commands.SubmitLeave(outcome.SessionId, 0);
        }

        // 쌓기: 호스트가 접시와 함께 선점해 준 주문의 레시피로 미니게임을 연다.
        private void RunStack(PlayerAvatar player, InteractOutcome outcome)
        {
            Order order = Game.State.FindOrder(outcome.OrderId);
            if (order == null)
            {
                Game.Commands.SubmitLeave(outcome.SessionId, 0);
                return;
            }

            bool started = Game.Session.Begin(Game.StackPrefab, player, PlayerActivity.PlayingStack,
                configure: g => ((StackMiniGame)g).SetRecipe(new List<IngredientType>(order.Recipe)),
                onResult: result =>
                {
                    Game.SetSideOrder(null);
                    Game.Commands.SubmitResult(outcome.SessionId, result);
                });

            if (started) Game.SetSideOrder(order, SideOrderStyle.Ticket);   // 쌓기는 오른쪽에 전체 주문서
            else Game.Commands.SubmitLeave(outcome.SessionId, 0);
        }

        // 설거지: 호스트가 정해 준 접시 수만큼 연다. 끝까지 닦으면 전부, Esc로 나가면 완전히 닦은 접시만큼만 복구한다.
        private void RunDish(PlayerAvatar player, InteractOutcome outcome)
        {
            bool started = Game.Session.Begin(Game.DishPrefab, player, PlayerActivity.Washing,
                configure: g => ((DishWashMiniGame)g).SetDirtyPlates(outcome.Amount),
                onResult: result => Game.Commands.SubmitResult(outcome.SessionId, result),
                onLeave: g => Game.Commands.SubmitLeave(outcome.SessionId, ((DishWashMiniGame)g).PlatesCleaned));

            if (!started) Game.Commands.SubmitLeave(outcome.SessionId, 0);
        }

        // 재료 손질: 호스트가 정해 준 인분 수만큼 다진다. 끝까지 하면 전부, Esc로 나가면 다 다진 인분만큼만 채운다.
        private void RunPrep(PlayerAvatar player, InteractOutcome outcome)
        {
            bool started = Game.Session.Begin(Game.PrepPrefab, player, PlayerActivity.Chopping,
                configure: g => ((PrepChopMiniGame)g).SetServings(outcome.Amount),
                onResult: result => Game.Commands.SubmitResult(outcome.SessionId, result),
                onLeave: g => Game.Commands.SubmitLeave(outcome.SessionId, ((PrepChopMiniGame)g).ServingsDone));

            if (!started) Game.Commands.SubmitLeave(outcome.SessionId, 0);
        }
    }
}
