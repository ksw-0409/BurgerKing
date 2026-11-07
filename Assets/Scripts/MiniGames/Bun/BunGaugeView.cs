using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // 로직 값을 UI에 반영만 한다. 모든 요소는 Image(스프라이트 슬롯)라 도트 아트로 교체해도 코드 수정이 없다.
    public class BunGaugeView : MonoBehaviour
    {
        [Header("게이지 (판정용, 기본은 숨김)")]
        [SerializeField] private bool showGauge = false;
        [SerializeField] private RectTransform bar;
        [SerializeField] private RectTransform oneStarZone;
        [SerializeField] private RectTransform twoStarZone;
        [SerializeField] private RectTransform threeStarZone;
        [SerializeField] private RectTransform marker;

        [Header("번 (좌표는 Bun 컨테이너 기준, 중심이 원점)")]
        [SerializeField] private RectTransform bunWhole;
        [SerializeField] private RectTransform bunLeft;
        [SerializeField] private RectTransform bunRight;
        [Tooltip("반쪽 안의 통 번 그림 (반쪽은 Mask). 비우면 반쪽 Image를 그대로 늘려 그린다")]
        [SerializeField] private RectTransform bunLeftArt;
        [SerializeField] private RectTransform bunRightArt;
        [Tooltip("칼이 좌우로 움직이는 범위. 번 너비와 맞추면 번 양끝이 마커 0/1")]
        [SerializeField] private float travelWidth = 300f;

        [Header("칼 (마커 역할: 번 위에서 좌우로 움직이고, 입력 시 12시→6시로 내려온다)")]
        [SerializeField] private RectTransform knife;
        [SerializeField] private float knifeHoverY = 125f;
        [SerializeField] private float knifeEndY = -35f;
        [SerializeField] private float knifeDropDuration = 0.15f;
        [Tooltip("어디서 멈춰도 두 동강이 나도록 보장하는 한쪽 조각의 최소 너비")]
        [SerializeField, Min(1f)] private float minPieceWidth = 30f;

        [Header("갈라지기")]
        [SerializeField] private float splitDistance = 40f;
        [SerializeField] private float splitAngle = 4f;
        [SerializeField] private float splitDuration = 0.25f;

        [Header("별")]
        [SerializeField] private RectTransform[] starRects;
        [SerializeField] private Image[] starImages;
        [SerializeField] private Color starOnColor = Color.white;
        [SerializeField] private Color starOffColor = new Color(1f, 1f, 1f, 0.25f);
        [SerializeField] private float starInterval = 0.04f;
        [SerializeField] private float starPopDuration = 0.12f;

        public void ApplySettings(BunGaugeSettings settings)
        {
            SetZone(oneStarZone, settings.oneStarHalfWidth);
            SetZone(twoStarZone, settings.twoStarHalfWidth);
            SetZone(threeStarZone, settings.threeStarHalfWidth);
            bar.gameObject.SetActive(showGauge);
            ResetVisuals();
        }

        // 마커(0~1)를 게이지 바(숨김 가능)와 칼 위치 양쪽에 반영한다.
        public void SetMarker(float normalized)
        {
            marker.anchorMin = new Vector2(normalized, marker.anchorMin.y);
            marker.anchorMax = new Vector2(normalized, marker.anchorMax.y);
            marker.anchoredPosition = new Vector2(0f, marker.anchoredPosition.y);

            knife.anchoredPosition = new Vector2(MarkerToX(normalized), knifeHoverY);
        }

        // 자르기 연출 → 별 등장. 호출한 쪽이 yield return으로 끝날 때까지 기다릴 수 있다.
        public IEnumerator PlayResult(int stars, float cutPosition)
        {
            yield return CutRoutine(cutPosition);
            yield return StarsRoutine(stars);
        }

        // 칼 연출과 별 연출을 따로 쓰기 위한 분리 버전. 별 단계만 Space로 건너뛸 수 있게 한다.
        public IEnumerator PlayCut(float cutPosition) => CutRoutine(cutPosition);
        public IEnumerator PlayStars(int stars) => StarsRoutine(stars);

        // 연출 없이 최종 별 상태를 바로 보여준다 (별 3개를 모두 켜고, 받은 별만 밝게).
        public void ShowStarsInstant(int earned)
        {
            for (int i = 0; i < starRects.Length; i++)
            {
                starImages[i].color = i < earned ? starOnColor : starOffColor;
                starRects[i].localScale = Vector3.one;
                starRects[i].gameObject.SetActive(true);
            }
        }

        private float MarkerToX(float normalized) => (normalized - BunGaugeLogic.Center) * travelWidth;

        private void ResetVisuals()
        {
            bunWhole.gameObject.SetActive(true);
            bunLeft.gameObject.SetActive(false);
            bunRight.gameObject.SetActive(false);
            bunLeft.localRotation = Quaternion.identity;
            bunRight.localRotation = Quaternion.identity;

            knife.anchoredPosition = new Vector2(0f, knifeHoverY);
            knife.gameObject.SetActive(true);

            foreach (var s in starRects)
            {
                s.localScale = Vector3.one;
                s.gameObject.SetActive(false);
            }
        }

        private IEnumerator CutRoutine(float cutPosition)
        {
            float stopX = MarkerToX(cutPosition);

            // 칼이 번 밖에 멈춰도 항상 두 동강이 나도록, 각 조각이 최소 너비를 갖게 번 안쪽으로 보정한다
            float halfW = bunWhole.sizeDelta.x * 0.5f;
            float height = bunWhole.sizeDelta.y;
            float margin = Mathf.Min(minPieceWidth, halfW);
            float bunCutX = Mathf.Clamp(stopX, -halfW + margin, halfW - margin);

            // 칼이 위(12시)에서 아래(6시)로 내려온다. 보정이 필요하면 내려오면서 번 안쪽으로 미끄러진다
            yield return Animate(knifeDropDuration, t =>
                knife.anchoredPosition = new Vector2(Mathf.Lerp(stopX, bunCutX, t),
                                                     Mathf.Lerp(knifeHoverY, knifeEndY, t * t)));
            knife.gameObject.SetActive(false);

            // 칼 위치를 기준으로 좌/우 조각 크기를 나눈다 (중앙에서 벗어날수록 조각이 비대칭)
            float leftW = bunCutX + halfW;
            float rightW = halfW * 2f - leftW;
            Vector2 leftRest = new Vector2(-halfW + leftW * 0.5f, 0f);
            Vector2 rightRest = new Vector2(bunCutX + rightW * 0.5f, 0f);

            bunLeft.sizeDelta = new Vector2(leftW, height);
            bunRight.sizeDelta = new Vector2(rightW, height);
            bunLeft.anchoredPosition = leftRest;
            bunRight.anchoredPosition = rightRest;
            // 도트 번이 늘어나지 않게, 반쪽 안의 통 번 그림을 원래 자리에 두고 반쪽 칸으로 잘라 보인다
            PlaceArt(bunLeftArt, leftRest, height);
            PlaceArt(bunRightArt, rightRest, height);

            bunWhole.gameObject.SetActive(false);
            bunLeft.gameObject.SetActive(true);
            bunRight.gameObject.SetActive(true);

            // 좌우로 갈라진다
            yield return Animate(splitDuration, t =>
            {
                float e = 1f - (1f - t) * (1f - t);   // ease-out
                bunLeft.anchoredPosition = leftRest + Vector2.left * (splitDistance * e);
                bunRight.anchoredPosition = rightRest + Vector2.right * (splitDistance * e);
                bunLeft.localRotation = Quaternion.Euler(0f, 0f, splitAngle * e);
                bunRight.localRotation = Quaternion.Euler(0f, 0f, -splitAngle * e);
            });
        }

        private IEnumerator StarsRoutine(int earned)
        {
            for (int i = 0; i < starRects.Length; i++)
            {
                starImages[i].color = i < earned ? starOnColor : starOffColor;
                starRects[i].localScale = Vector3.zero;
                starRects[i].gameObject.SetActive(true);

                var rect = starRects[i];
                yield return Animate(starPopDuration, t =>
                {
                    // 0 → 1.3 → 1 로 튀어 오르는 스케일
                    float s = t < 0.6f ? Mathf.Lerp(0f, 1.3f, t / 0.6f) : Mathf.Lerp(1.3f, 1f, (t - 0.6f) / 0.4f);
                    rect.localScale = Vector3.one * s;
                });
                yield return new WaitForSeconds(starInterval);
            }
        }

        private void PlaceArt(RectTransform art, Vector2 pieceRest, float height)
        {
            if (art == null) return;
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(bunWhole.sizeDelta.x, height);
            art.anchoredPosition = -pieceRest;
            art.localRotation = Quaternion.identity;
        }

        private static IEnumerator Animate(float duration, System.Action<float> step)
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

        private static void SetZone(RectTransform zone, float halfWidth)
        {
            if (zone == null) return;
            zone.anchorMin = new Vector2(BunGaugeLogic.Center - halfWidth, zone.anchorMin.y);
            zone.anchorMax = new Vector2(BunGaugeLogic.Center + halfWidth, zone.anchorMax.y);
            zone.offsetMin = new Vector2(0f, zone.offsetMin.y);
            zone.offsetMax = new Vector2(0f, zone.offsetMax.y);
        }
    }
}
