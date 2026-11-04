using BurgerCoop.Core;
using System.Collections.Generic;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 장소 공통. 켜져 있는 장소는 정적 목록에 등록되어 플레이어가 가까운 것을 찾는다.
    // 상태는 직접 바꾸지 않고 Commands로 요청하며, 호스트의 판정을 받은 뒤에 화면을 연다.
    public abstract class Station : MonoBehaviour, IInteractable
    {
        public static readonly List<Station> All = new List<Station>();

        [SerializeField] private string label = "STATION";

        protected static GameManager Game => GameManager.Instance;

        public Transform Anchor => transform;
        public string Label => label;
        public abstract StationId Id { get; }

        // 내 화면의 프롬프트용. 상대의 행동이 아직 반영되지 않았을 수 있어 최종 판정은 호스트가 한다.
        public bool CanInteract(PlayerAvatar player, out string reason)
        {
            reason = KitchenRules.UnavailableReason(Game.State, Id);
            return reason == null;
        }

        public void Interact(PlayerAvatar player)
        {
            Game.Commands.Interact(Id, outcome =>
            {
                if (!outcome.Accepted)
                {
                    Game.Notify(outcome.Reason);
                    return;
                }

                if (outcome.Notice != null) Game.Notify(outcome.Notice);
                OnAccepted(player, outcome);
            });
        }

        protected abstract void OnAccepted(PlayerAvatar player, InteractOutcome outcome);

        protected virtual void OnEnable()
        {
            All.Add(this);
        }
        protected virtual void OnDisable() => All.Remove(this);
    }
}
