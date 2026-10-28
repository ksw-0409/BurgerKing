using BurgerCoop.Core;
using System.Collections.Generic;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 장소 공통. 켜져 있는 장소는 정적 목록에 등록되어 플레이어가 가까운 것을 찾는다.
    // 상태 변경은 항상 KitchenState의 명령으로만 한다.
    public abstract class Station : MonoBehaviour, IInteractable
    {
        public static readonly List<Station> All = new List<Station>();

        [SerializeField] private string label = "STATION";

        protected static GameManager Game => GameManager.Instance;

        public Transform Anchor => transform;
        public string Label => label;

        public abstract bool CanInteract(PlayerAvatar player, out string reason);
        public abstract void Interact(PlayerAvatar player);

        protected virtual void OnEnable()
        {
            All.Add(this);
        }
        protected virtual void OnDisable() => All.Remove(this);
    }
}
