using System;
using System.Collections;
using UnityEngine;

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
    }
}
