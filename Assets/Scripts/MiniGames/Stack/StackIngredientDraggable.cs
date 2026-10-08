using UnityEngine;
using UnityEngine.EventSystems;

namespace BurgerCoop.MiniGames
{
    // 재료 버튼을 끌 수 있게 하는 얇은 어댑터. 실제 처리는 전부 StackAssemblyView가 한다.
    // 뷰가 Awake에서 각 재료 버튼에 자동으로 붙인다.
    public class StackIngredientDraggable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private StackAssemblyView view;
        private int slot;

        public void Init(StackAssemblyView owner, int slotIndex)
        {
            view = owner;
            slot = slotIndex;
        }

        public void OnBeginDrag(PointerEventData eventData) => view.BeginDrag(slot, eventData.position);
        public void OnDrag(PointerEventData eventData) => view.Drag(slot, eventData.position);
        public void OnEndDrag(PointerEventData eventData) => view.EndDrag(slot, eventData.position);
    }
}
