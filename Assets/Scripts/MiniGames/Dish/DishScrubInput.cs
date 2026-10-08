using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.MiniGames
{
    // 마우스 왼쪽 버튼을 누른 채 움직이는 문지르기 입력. 화면 좌표와 눌림 상태만 제공한다.
    public class DishScrubInput : MonoBehaviour
    {
        // 마우스가 없거나(터치 전용 등) 눌려 있지 않으면 false
        public bool TryGetPointer(out Vector2 screenPosition, out bool isHeld)
        {
            var mouse = Mouse.current;
            if (mouse == null)
            {
                screenPosition = default;
                isHeld = false;
                return false;
            }

            screenPosition = mouse.position.ReadValue();
            isHeld = mouse.leftButton.isPressed;
            return true;
        }
    }
}
