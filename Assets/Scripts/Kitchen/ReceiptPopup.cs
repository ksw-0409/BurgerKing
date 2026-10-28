using BurgerCoop.Core;
using System.Collections;
using BurgerCoop.MiniGames;
using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 서빙하면 계산서가 3시 방향에서 가운데로 날아와 잠깐 보이고 12시 방향으로 사라진다.
    public class ReceiptPopup : MonoBehaviour
    {
        [SerializeField] private ReceiptView receiptPrefab;

        [Header("위치 / 크기")]
        [SerializeField, Min(0.5f)] private float receiptScale = 1.6f;
        [SerializeField] private Vector2 restPosition = Vector2.zero;
        [Tooltip("날아오기 시작하는 자리 (기본: 3시 방향 화면 밖)")]
        [SerializeField] private Vector2 enterOffset = new Vector2(1400f, 0f);
        [Tooltip("사라질 때 날아가는 거리 (기본: 12시 방향 화면 밖)")]
        [SerializeField] private Vector2 exitOffset = new Vector2(0f, 1100f);

        [Header("모션")]
        [SerializeField, Min(0.05f)] private float flyInDuration = 0.3f;
        [SerializeField, Min(0f)] private float overshoot = 1.1f;
        [SerializeField] private float enterTilt = 12f;
        [SerializeField] private float exitTilt = 8f;
        [Tooltip("다 도착한 뒤 확인할 수 있게 머무는 시간 (Space로 건너뛸 수 있다)")]
        [SerializeField, Min(0f)] private float holdSeconds = 0.7f;
        [SerializeField, Min(0.05f)] private float closeDuration = 0.12f;

        private ReceiptView receipt;
        private RectTransform panel;
        private Coroutine routine;
        private PlayerAvatar frozen;   // 보여주는 동안 움직이지 못하게 잡아 둔 플레이어

        private void Awake()
        {
            receipt = Instantiate(receiptPrefab, transform);
            panel = receipt.Rect;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.gameObject.SetActive(false);
        }

        private void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.ServedBy += Show;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.ServedBy -= Show;
            Unfreeze();
        }

        public void Show(ServeResult result, PlayerAvatar player)
        {
            receipt.Fill(result);
            if (routine != null) StopCoroutine(routine);
            Freeze(player);
            routine = StartCoroutine(Play());
        }

        private void Freeze(PlayerAvatar player)
        {
            Unfreeze();
            frozen = player;
            if (frozen != null) frozen.SetMovementLocked(true);
        }

        private void Unfreeze()
        {
            if (frozen != null) frozen.SetMovementLocked(false);
            frozen = null;
        }

        private IEnumerator Play()
        {
            panel.gameObject.SetActive(true);

            Vector2 from = restPosition + enterOffset;
            yield return UiTween.Animate(flyInDuration, t =>
            {
                float e = StackAssemblyView.EaseOutBack(t, overshoot);
                panel.anchoredPosition = Vector2.LerpUnclamped(from, restPosition, e);
                panel.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(enterTilt, 0f, e));
                panel.localScale = Vector3.one * (receiptScale * Mathf.Lerp(0.85f, 1f, t));
            });
            panel.anchoredPosition = restPosition;
            panel.localRotation = Quaternion.identity;
            panel.localScale = Vector3.one * receiptScale;

            yield return UiTween.WaitOrSpace(holdSeconds);   // Space로 바로 넘길 수 있다

            Unfreeze();   // 계산서가 떠나기 시작하면 다시 움직일 수 있다
            yield return UiTween.Animate(closeDuration, t =>
            {
                float e = t * t;   // 가속하며 12시 방향으로 휙 날아간다
                panel.anchoredPosition = restPosition + exitOffset * e;
                panel.localRotation = Quaternion.Euler(0f, 0f, exitTilt * e);
            });

            panel.gameObject.SetActive(false);
            routine = null;
        }
    }
}
