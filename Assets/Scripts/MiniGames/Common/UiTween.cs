using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.MiniGames
{
    public static class UiTween
    {
        // duration 동안 step(0~1)을 매 프레임 호출하고, 마지막에 step(1)을 보장한다.
        public static IEnumerator Animate(float duration, Action<float> step)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                step(Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            step(1f);
        }

        // seconds 동안 기다리되, Space를 누르면 바로 끝난다.
        public static IEnumerator WaitOrSpace(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) yield break;
                elapsed += Time.deltaTime;
                yield return null;
            }
        }
    }
}
