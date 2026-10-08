using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // 결과 별을 하나씩 튀어나오게 보여주는 공통 뷰. 받은 별은 밝게, 못 받은 별은 흐리게 표시한다.
    public class StarPopView : MonoBehaviour
    {
        [SerializeField] private RectTransform[] starRects;
        [SerializeField] private Image[] starImages;
        [SerializeField] private Color starOnColor = Color.white;
        [SerializeField] private Color starOffColor = new Color(1f, 1f, 1f, 0.25f);
        [SerializeField] private float starInterval = 0.12f;
        [SerializeField] private float starPopDuration = 0.22f;

        public void Hide()
        {
            foreach (var s in starRects)
            {
                s.localScale = Vector3.one;
                s.gameObject.SetActive(false);
            }
        }

        // 연출 없이 최종 상태를 바로 보여준다 (별 3개 모두 켜고, 받은 별만 밝게). 연출 건너뛰기에 쓴다.
        public void ShowInstant(int earned)
        {
            for (int i = 0; i < starRects.Length; i++)
            {
                starImages[i].color = i < earned ? starOnColor : starOffColor;
                starRects[i].localScale = Vector3.one;
                starRects[i].gameObject.SetActive(true);
            }
        }

        public IEnumerator Play(int earned)
        {
            for (int i = 0; i < starRects.Length; i++)
            {
                starImages[i].color = i < earned ? starOnColor : starOffColor;
                starRects[i].localScale = Vector3.zero;
                starRects[i].gameObject.SetActive(true);

                var rect = starRects[i];
                yield return UiTween.Animate(starPopDuration, t =>
                {
                    // 0 → 1.3 → 1 로 튀어 오르는 스케일
                    float s = t < 0.6f ? Mathf.Lerp(0f, 1.3f, t / 0.6f) : Mathf.Lerp(1.3f, 1f, (t - 0.6f) / 0.4f);
                    rect.localScale = Vector3.one * s;
                });
                yield return new WaitForSeconds(starInterval);
            }
        }
    }
}
