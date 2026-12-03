using BurgerCoop.Core;
using System;
using System.Collections.Generic;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 2~5) 미니게임을 여는 장소. 판정은 내 컴퓨터에서 하고 결과만 Commands로 보낸다.
    public class MiniGameStation : Station, IItemDestination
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

        public bool IsRelay => false;

        // 번 자르기는 번, 패티 굽기는 고기, 재료 손질은 야채, 설거지는 더러운 접시를 받는다. 쌓기는 쌓기대(StackTray)가 받는다.
        public bool Accepts(CarryItem held) => held != CarryItem.None && held == RequiredItem;

        private CarryItem RequiredItem
        {
            get
            {
                switch (kind)
                {
                    case Kind.Bun: return CarryItem.Bun;
                    case Kind.Patty: return CarryItem.Meat;
                    case Kind.Prep: return CarryItem.Veggie;
                    case Kind.Dish: return CarryItem.DirtyPlate;
                    default: return CarryItem.None;
                }
            }
        }

        // 번 자르기는 번을, 패티 굽기는 고기를, 재료 손질은 야채를 들고 와야 한다.
        // 쌓기는 손 조건이 없고, 쌓기대에 재료가 다 놓였는지는 규칙이 본다.
        protected override string PlayerReason(PlayerAvatar player)
        {
            switch (kind)
            {
                case Kind.Bun:
                    return player.Held == CarryItem.Bun ? null : "NEED A BUN - PRESS E AT BUN STORAGE";
                case Kind.Patty:
                    return player.Held == CarryItem.Meat ? null : "NEED MEAT - TAKE IT FROM THE PASS";
                case Kind.Prep:
                    return player.Held == CarryItem.Veggie ? null : "NEED VEGGIES - PRESS E AT VEGGIE STORAGE";
                case Kind.Dish:
                    return player.Held == CarryItem.DirtyPlate ? null : "NEED DIRTY PLATES - TAKE THEM FROM THE RETURN";
                default:
                    return null;
            }
        }

        protected override void OnAccepted(PlayerAvatar player, InteractOutcome outcome)
        {
            switch (kind)
            {
                case Kind.Bun:
                    RunStep(player, outcome, Game.BunPrefab, PlayerActivity.PlayingBun, null);
                    break;
                case Kind.Patty:
                    RunStep(player, outcome, Game.PattyPrefab, PlayerActivity.PlayingPatty,
                        (g, order) =>
                        {
                            var patty = (PattyMiniGame)g;
                            patty.SetDoneness(order.Info.Doneness);   // 레시피 굽기만큼 굽는다
                            patty.SetSeed(outcome.Seed);              // 호스트가 같은 성공 구간으로 재현할 수 있게
                        });
                    break;
                case Kind.Stack: RunStack(player, outcome); break;
                case Kind.Dish: RunDish(player, outcome); break;
                case Kind.Prep: RunPrep(player, outcome); break;
            }
        }

        // 번/패티: 호스트가 선점해 준 주문으로 연다. 끝나면 별을 보낸다. 중간에 나갈 수 없다.
        // 결과물은 호스트가 조리대 위에 올리고(StationOutput이 띄운다), 플레이어가 E로 집어 간다.
        // 잘못 구운 패티는 결과물이 없어 고기를 다시 가져와 새로 구워야 한다.
        // 미니게임이 실제로 열렸을 때만 들고 온 재료를 쓴다. 호스트가 거절하면 재료는 손에 그대로 남는다.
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

            if (started)
            {
                player.SetHeld(CarryItem.None);
                Game.SetSideOrder(order);   // 번/패티는 몇 번 주문인지만 띄워 둔다
            }
            else Game.Commands.SubmitLeave(outcome.SessionId, 0);
        }

        // 쌓기: 호스트가 접시와 함께 선점해 준 주문의 레시피로 미니게임을 연다. 완성한 버거는 조리대 위에 남는다.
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

        // 설거지: 들고 온 더러운 접시를 전부 설거지통에 넣고 연다. 닦은 접시는 싱크대 위에 깨끗한 접시로 남는다.
        // Esc로 나가면 다 닦은 접시만 인정되고, 덜 닦은 접시는 손에 돌려준다.
        private void RunDish(PlayerAvatar player, InteractOutcome outcome)
        {
            int plates = player.HeldCount;
            ItemSpot[] trail = player.HeldTrail;   // 덜 닦은 접시를 돌려줄 때 원래 자취도 같이 돌려준다
            bool started = Game.Session.Begin(Game.DishPrefab, player, PlayerActivity.Washing,
                configure: g => ((DishWashMiniGame)g).SetDirtyPlates(plates),
                onResult: result => Game.Commands.SubmitResult(outcome.SessionId,
                    new MiniGameResult(result.type, result.stars, result.accuracy, plates, result.log)),
                onLeave: g =>
                {
                    int cleaned = Mathf.Min(((DishWashMiniGame)g).PlatesCleaned, plates);
                    Game.Commands.SubmitLeave(outcome.SessionId, cleaned, g.Log);
                    if (plates > cleaned) player.SetHeld(new ItemStack(CarryItem.DirtyPlate, plates - cleaned), trail);
                });

            if (started) player.SetHeld(CarryItem.None);
            else Game.Commands.SubmitLeave(outcome.SessionId, 0);
        }

        // 재료 손질: 들고 온 야채 하나를 다진다. 다진 야채는 도마 위에 남는다. 미니게임이 열리면 야채를 쓰고,
        // 다 다지기 전에 Esc로 나가면 다진 게 없으니 야채를 손에 돌려준다.
        private void RunPrep(PlayerAvatar player, InteractOutcome outcome)
        {
            ItemSpot[] trail = player.HeldTrail;
            bool started = Game.Session.Begin(Game.PrepPrefab, player, PlayerActivity.Chopping,
                configure: null,
                onResult: result => Game.Commands.SubmitResult(outcome.SessionId, result),
                onLeave: g =>
                {
                    Game.Commands.SubmitLeave(outcome.SessionId, 0);
                    player.SetHeld(new ItemStack(CarryItem.Veggie, 1), trail);
                });

            if (started) player.SetHeld(CarryItem.None);
            else Game.Commands.SubmitLeave(outcome.SessionId, 0);
        }
    }
}
