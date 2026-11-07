using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // 패티 한 면의 모습. Cook 0 = 생고기, 1 = 다 익음. Char 0 = 안 탐, 1 = 새까맣게 탐.
    public struct PattyLook
    {
        public float Cook;
        public float Char;

        public PattyLook(float cook, float charAmount)
        {
            Cook = cook;
            Char = charAmount;
        }

        public static PattyLook Lerp(PattyLook a, PattyLook b, float t) =>
            new PattyLook(Mathf.Lerp(a.Cook, b.Cook, t), Mathf.Lerp(a.Char, b.Char, t));
    }

    // 로직 값을 UI에 반영만 한다. 모든 요소는 Image(스프라이트 슬롯)라 도트 아트로 교체해도 코드 수정이 없다.
    // 성공/퍼펙트 구간은 Image Type=Filled, Radial360, Origin=Top, Clockwise 로 가정한다.
    // 화면 중앙에는 패티 굽는 화면이 있고, 스킬체크 게이지는 라운드마다 그 주변 랜덤 위치에 뜬다.
    public class PattyGrillView : MonoBehaviour
    {
        [Header("스킬체크 게이지 (라운드마다 랜덤 위치에 등장)")]
        [SerializeField] private RectTransform gauge;
        [SerializeField] private RectTransform needle;       // pivot = 아래 중앙, 게이지 중심에 위치
        [SerializeField] private Image zoneImage;
        [SerializeField] private Image perfectImage;
        [Tooltip("중앙(패티)에서 게이지 중심까지의 최소 거리 (가로, 세로). 패티와 겹치지 않게 잡는다")]
        [SerializeField] private Vector2 gaugeMinRadius = new Vector2(440f, 340f);
        [Tooltip("중앙에서 게이지 중심까지의 최대 거리 (가로, 세로). 화면 밖으로 나가지 않게 잡는다")]
        [SerializeField] private Vector2 gaugeMaxRadius = new Vector2(700f, 380f);
        [SerializeField] private float gaugePopDuration = 0.1f;

        [Header("패티 (중앙)")]
        [SerializeField] private RectTransform pattyRect;
        [SerializeField] private Image pattyImage;
        [Tooltip("생고기 그림 위에 겹친 익은 패티 그림. 익은 정도만큼 보인다. 비우면 pattyImage에 색을 입힌다")]
        [SerializeField] private Image cookedLayer;
        [Tooltip("익은 그림 위에 겹친 탄 패티 그림")]
        [SerializeField] private Image burntLayer;
        [SerializeField] private Color rawColor = new Color(0.85f, 0.15f, 0.15f, 1f);      // 처음엔 빨간 생고기
        [SerializeField] private Color cookedColor = new Color(0.45f, 0.26f, 0.14f, 1f);
        [SerializeField] private Color burntColor = new Color(0.08f, 0.07f, 0.07f, 1f);
        [Tooltip("한 면에 탄 라운드가 있으면 이 비율만큼 탄 모습을 섞는다")]
        [SerializeField, Range(0f, 1f)] private float burntBlend = 0.5f;
        [SerializeField] private float outcomeDuration = 0.15f;

        private PattyLook currentLook;

        [Header("패티 뒤집기")]
        [SerializeField] private float flipDuration = 0.35f;
        [SerializeField] private float flipHeight = 110f;

        [Header("라운드 결과 점")]
        [SerializeField] private Image[] roundDots;
        [SerializeField] private Color dotPendingColor = new Color(0.4f, 0.4f, 0.4f, 1f);
        [SerializeField] private Color dotSuccessColor = new Color(0.3f, 0.85f, 0.3f, 1f);
        [SerializeField] private Color dotRawColor = new Color(0.95f, 0.85f, 0.2f, 1f);
        [SerializeField] private Color dotBurntColor = new Color(0.9f, 0.2f, 0.2f, 1f);

        [Header("별")]
        [SerializeField] private StarPopView starPop;

        // rounds: 이번에 굽는 횟수. 그보다 많은 라운드 점은 숨긴다.
        public void ResetAll(int rounds)
        {
            HideGauge();
            SetNeedle(0f);
            ApplyLook(new PattyLook(0f, 0f));
            pattyRect.localScale = Vector3.one;
            pattyRect.anchoredPosition = Vector2.zero;
            for (int i = 0; i < roundDots.Length; i++)
            {
                roundDots[i].color = dotPendingColor;
                roundDots[i].gameObject.SetActive(i < rounds);
            }
            starPop.Hide();
        }

        // 익은 정도(0~1)와 탄 여부로 패티 모습을 정한다. 0 = 생고기, 1 = 완전히 익음.
        public PattyLook LookOf(float cookProgress, bool burnt) =>
            new PattyLook(Mathf.Clamp01(cookProgress), burnt ? burntBlend : 0f);

        // 생고기 그림 위에 익은 그림과 탄 그림을 겹쳐, 투명도로 익는 모습을 보인다.
        // 겹친 그림이 없으면 예전처럼 한 장에 색을 입힌다.
        private void ApplyLook(PattyLook look)
        {
            currentLook = look;
            if (cookedLayer == null || burntLayer == null)
            {
                Color c = Color.Lerp(rawColor, cookedColor, look.Cook);
                pattyImage.color = Color.Lerp(c, burntColor, look.Char);
                return;
            }
            pattyImage.color = Color.white;
            cookedLayer.color = new Color(1f, 1f, 1f, look.Cook);
            burntLayer.color = new Color(1f, 1f, 1f, look.Char);
        }

        // 게이지를 랜덤 위치(angle01, radius01은 로직이 시드로 정한 0~1 값)에 띄운다.
        public IEnumerator ShowGauge(float zoneStart, float zoneEnd, float perfectHalfWidth,
                                     float angle01, float radius01)
        {
            gauge.anchoredPosition = GaugeOffset(angle01, radius01, gaugeMinRadius, gaugeMaxRadius);

            SetArc(zoneImage, zoneStart, zoneEnd - zoneStart);
            SetArc(perfectImage, (zoneStart + zoneEnd) * 0.5f - perfectHalfWidth, perfectHalfWidth * 2f);
            SetNeedle(0f);

            gauge.localScale = Vector3.zero;
            gauge.gameObject.SetActive(true);
            yield return UiTween.Animate(gaugePopDuration, t =>
            {
                // 살짝 오버슈트하며 커지는 등장
                float s = t < 0.7f ? Mathf.Lerp(0f, 1.1f, t / 0.7f) : Mathf.Lerp(1.1f, 1f, (t - 0.7f) / 0.3f);
                gauge.localScale = Vector3.one * s;
            });
        }

        // 중앙 기준 게이지 위치. 타원이 아니라 사각형에 가까운 곡선(squircle)을 써서,
        // 대각선 방향에서도 중앙의 패티/팬 모서리와 겹치지 않게 한다.
        public static Vector2 GaugeOffset(float angle01, float radius01, Vector2 minRadius, Vector2 maxRadius)
        {
            float rad = angle01 * Mathf.PI * 2f;
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float rx = Mathf.Lerp(minRadius.x, maxRadius.x, radius01);
            float ry = Mathf.Lerp(minRadius.y, maxRadius.y, radius01);
            return new Vector2(rx * Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)),
                               ry * Mathf.Sign(s) * Mathf.Sqrt(Mathf.Abs(s)));
        }

        public void HideGauge()
        {
            gauge.gameObject.SetActive(false);
            zoneImage.gameObject.SetActive(false);
            perfectImage.gameObject.SetActive(false);
        }

        public void SetNeedle(float angle)
        {
            needle.localRotation = Quaternion.Euler(0f, 0f, -angle);   // 시계방향
        }

        // 결과에 맞춰 점 색을 바꾸고, 패티를 목표 색으로 익힌다. 성공은 튀어 오르고 실패는 흔들린다.
        public IEnumerator PlayOutcome(int roundIndex, PattyRoundOutcome outcome, PattyLook target)
        {
            if (roundIndex >= 0 && roundIndex < roundDots.Length)
                roundDots[roundIndex].color = DotColor(outcome);

            bool success = outcome == PattyRoundOutcome.Success || outcome == PattyRoundOutcome.Perfect;
            PattyLook from = currentLook;
            yield return UiTween.Animate(outcomeDuration, t =>
            {
                ApplyLook(PattyLook.Lerp(from, target, t));
                if (success)
                {
                    pattyRect.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t * Mathf.PI));
                }
                else
                {
                    float shake = Mathf.Sin(t * Mathf.PI * 6f) * 14f * (1f - t);
                    pattyRect.anchoredPosition = new Vector2(shake, 0f);
                }
            });
            pattyRect.localScale = Vector3.one;
            pattyRect.anchoredPosition = Vector2.zero;
        }

        // 패티를 위로 띄워 뒤집는다. 가장 얇아지는 순간(뒤집히는 중간)에 반대쪽 면 모습으로 바뀐다.
        public IEnumerator PlayFlip(PattyLook newSide)
        {
            bool swapped = false;
            yield return UiTween.Animate(flipDuration, t =>
            {
                pattyRect.localScale = new Vector3(1f, Mathf.Abs(Mathf.Cos(t * Mathf.PI)), 1f);
                pattyRect.anchoredPosition = new Vector2(0f, Mathf.Sin(t * Mathf.PI) * flipHeight);
                if (!swapped && t >= 0.5f)
                {
                    swapped = true;
                    ApplyLook(newSide);
                }
            });
            pattyRect.localScale = Vector3.one;
            pattyRect.anchoredPosition = Vector2.zero;
        }

        public IEnumerator PlayStars(int stars) => starPop.Play(stars);

        // 연출 없이 최종 별 상태를 바로 보여준다 (연출 건너뛰기용)
        public void ShowStarsInstant(int stars) => starPop.ShowInstant(stars);

        private Color DotColor(PattyRoundOutcome o)
        {
            switch (o)
            {
                case PattyRoundOutcome.Success:
                case PattyRoundOutcome.Perfect: return dotSuccessColor;
                case PattyRoundOutcome.Raw: return dotRawColor;
                case PattyRoundOutcome.Burnt: return dotBurntColor;
                default: return dotPendingColor;
            }
        }

        private static void SetArc(Image arc, float startAngle, float width)
        {
            arc.gameObject.SetActive(true);
            arc.fillAmount = Mathf.Clamp01(width / 360f);
            arc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -startAngle);
        }
    }
}
