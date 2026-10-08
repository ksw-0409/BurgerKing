using UnityEngine;

namespace BurgerCoop.Kitchen
{
    public interface IInteractable
    {
        Transform Anchor { get; }
        string Label { get; }

        // 지금 상호작용할 수 있는지. 못 하면 이유를 짧은 문구로 돌려준다.
        bool CanInteract(PlayerAvatar player, out string reason);
        void Interact(PlayerAvatar player);
    }
}
