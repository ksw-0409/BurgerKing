using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.MiniGames
{
    // 숫자키 1~9(넘패드 포함)로 재료를 고른다. 이벤트의 인덱스는 0부터 (키 1 = 0번째 재료 버튼).
    // 마우스 클릭은 재료 버튼이 직접 처리하므로 여기서는 다루지 않는다.
    public class StackIngredientInput : MonoBehaviour
    {
        private const int MaxKeys = 9;

        public event Action<int> IngredientChosen;

        private InputAction[] actions;

        private void Awake()
        {
            actions = new InputAction[MaxKeys];
            for (int i = 0; i < MaxKeys; i++)
            {
                int index = i;
                var action = new InputAction("Ingredient" + (i + 1), InputActionType.Button);
                action.AddBinding("<Keyboard>/" + (i + 1));
                action.AddBinding("<Keyboard>/numpad" + (i + 1));
                action.performed += _ => IngredientChosen?.Invoke(index);
                actions[i] = action;
            }
        }

        private void OnEnable()
        {
            foreach (var a in actions) a.Enable();
        }

        private void OnDisable()
        {
            foreach (var a in actions) a.Disable();
        }

        private void OnDestroy()
        {
            foreach (var a in actions) a.Dispose();
        }
    }
}
