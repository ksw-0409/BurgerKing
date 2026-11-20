using System;
using System.Collections;
using BurgerCoop.MiniGames;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.Kitchen
{
    // 결과창 등급을 도장 찍듯 보여주는 UI 연출. 크게 떠 있다가 가속하며 떨어져 박히고, 눌렸다 돌아오고,
    // 잉크가 퍼지고, 화면이 흔들린다. 부르는 쪽이 박히는 순간에 맞춰 조합한다.
    public static class StampEffect
    {
        private const float SquashScale = 0.9f;   // 박히는 순간 눌리는 정도
        private const float SquashShare = 0.45f;  // 반동 시간 중 눌리는 쪽 비율

        // 글자 하나의 투명도만 바꾸는 함수 (원래 색은 유지)
        public static Action<float> AlphaOf(Graphic graphic)
        {
            Color color = graphic.color;
            return a => graphic.color = new Color(color.r, color.g, color.b, color.a * a);
        }

        // 여러 개를 묶은 도장(테두리 + 글자)의 투명도를 한 번에 바꾸는 함수
        public static Action<float> AlphaOf(CanvasGroup group) => a => group.alpha = a;

        // fromScale 배 크기, 투명, fromTilt 기울기에서 시작해 duration 동안 가속하며 1배, toTilt로 떨어진다.
        public static IEnumerator Slam(RectTransform target, Action<float> setAlpha, float fromScale,
                                       float fromTilt, float toTilt, float duration)
        {
            target.gameObject.SetActive(true);
            yield return UiTween.Animate(duration, t =>
            {
                float e = t * t * t;   // 끝으로 갈수록 빨라져 "쾅" 하고 닿는다
                target.localScale = Vector3.one * Mathf.Lerp(fromScale, 1f, e);
                target.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(fromTilt, toTilt, e));
                setAlpha(Mathf.Clamp01(t * 2f));   // 반쯤 내려왔을 때 이미 다 보인다
            });
        }

        // 박힌 뒤 살짝 눌렸다가 원래 크기로 돌아온다.
        public static IEnumerator Squash(RectTransform target, float duration)
        {
            yield return UiTween.Animate(duration, t =>
            {
                float scale = t < SquashShare
                    ? Mathf.Lerp(1f, SquashScale, t / SquashShare)
                    : Mathf.Lerp(SquashScale, 1f, (t - SquashShare) / (1f - SquashShare));
                target.localScale = Vector3.one * scale;
            });
        }

        // 도장 테두리 같은 모양이 퍼져 나가며 사라진다. 다 끝나면 스스로 지운다.
        public static IEnumerator InkBurst(RectTransform ring, Graphic graphic, float toScale, float duration)
        {
            Action<float> setAlpha = AlphaOf(graphic);
            yield return UiTween.Animate(duration, t =>
            {
                float e = 1f - (1f - t) * (1f - t);   // 처음에 빠르게 퍼진다
                ring.localScale = Vector3.one * Mathf.Lerp(1f, toScale, e);
                setAlpha(1f - t);
            });
            UnityEngine.Object.Destroy(ring.gameObject);
        }

        // 점점 약해지며 흔들린다. 끝나면 원래 자리로 돌린다.
        public static IEnumerator Shake(RectTransform target, float amplitude, float duration)
        {
            Vector2 origin = target.anchoredPosition;
            yield return UiTween.Animate(duration, t =>
                target.anchoredPosition = origin + UnityEngine.Random.insideUnitCircle * (amplitude * (1f - t)));
            target.anchoredPosition = origin;
        }
    }
}
