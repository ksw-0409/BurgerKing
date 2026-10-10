using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // Canvas 위에 미니게임 프리팹을 띄우고 결과를 전달한다.
    // 나중에 네트워크 레이어는 ResultReady만 구독해 서버로 보내면 된다.
    public class MiniGameHost : MonoBehaviour
    {
        [SerializeField] private RectTransform container;

        [Header("등장 / 퇴장 (6시 방향에서 올라오고, 끝나면 6시로 내려간다)")]
        [Tooltip("화면 아래로 이만큼 내려가 있다가 올라온다 (Canvas 높이보다 크게)")]
        [SerializeField] private float slideDistance = 1200f;
        [SerializeField, Min(0.05f)] private float slideInDuration = 0.28f;
        [SerializeField, Min(0.05f)] private float slideOutDuration = 0.2f;
        [Tooltip("올라올 때 살짝 지나쳤다가 돌아오는 정도")]
        [SerializeField, Min(0f)] private float slideInOvershoot = 0.6f;

        [Header("배경 어두워짐 (다 올라온 뒤 켜지고, 내려가기 전에 꺼진다)")]
        [Tooltip("미니게임 프리팹 루트에 Image가 없을 때 쓰는 배경 색")]
        [SerializeField] private Color defaultDimColor = new Color(0.08f, 0.06f, 0.05f, 0.65f);
        [SerializeField, Min(0.02f)] private float dimInDuration = 0.12f;
        [SerializeField, Min(0.02f)] private float dimOutDuration = 0.1f;

        private GameObject current;
        private IMiniGame currentGame;
        private Coroutine routine;
        private Coroutine dimRoutine;
        private bool closing;
        private Image dim;
        private Color dimColor;

        // 배경 어두워짐은 호스트가 한 장으로 직접 그린다. 미니게임 루트의 Image는 색만 빌려 오고 투명하게 만든다.
        private void EnsureDim()
        {
            if (dim != null) return;
            var go = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(container, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            dim = go.GetComponent<Image>();
            dim.raycastTarget = false;
            dim.color = Color.clear;
            go.SetActive(false);
        }

        private void TakeDimColor(GameObject game)
        {
            EnsureDim();
            dim.transform.SetAsFirstSibling();   // 미니게임보다 뒤
            var rootImage = game.GetComponent<Image>();
            if (rootImage != null)
            {
                dimColor = rootImage.color;
                var clear = dimColor;
                clear.a = 0f;
                rootImage.color = clear;
            }
            else dimColor = defaultDimColor;
        }

        private IEnumerator FadeDim(float toAlpha, float duration)
        {
            dim.gameObject.SetActive(true);
            float from = dim.color.a;
            yield return UiTween.Animate(duration, t =>
            {
                float e = t * t * (3f - 2f * t);   // 서서히 켜지고 서서히 꺼진다
                dim.color = new Color(dimColor.r, dimColor.g, dimColor.b, Mathf.Lerp(from, toAlpha, e));
            });
            if (toAlpha <= 0f) dim.gameObject.SetActive(false);
        }

        private void HideDimNow()
        {
            if (dimRoutine != null) { StopCoroutine(dimRoutine); dimRoutine = null; }
            if (dim == null) return;
            dim.color = Color.clear;
            dim.gameObject.SetActive(false);
        }

        public bool IsPlaying => currentGame != null;
        public IMiniGame Current => currentGame;
        public event Action<MiniGameResult> ResultReady;

        // configure: Begin 직전에 호출된다. 쌓기의 SetRecipe, 설거지의 SetDirtyPlates처럼 시작 전에 값을 넣을 때 쓴다.
        // inputGuardSeconds: 시작 직후 이 시간 동안 미니게임의 Space 입력을 무시한다.
        //   (장소 상호작용에 쓴 Space가 번/패티 미니게임에 바로 들어가 판정되는 것을 막는다)
        public bool Play(GameObject prefab, Action<IMiniGame> configure = null, float inputGuardSeconds = 0f)
        {
            if (IsPlaying) return false;

            current = Instantiate(prefab, container);
            currentGame = current.GetComponent<IMiniGame>();
            if (currentGame == null)
            {
                Debug.LogError($"{prefab.name}에 IMiniGame 구현이 없습니다.", prefab);
                Destroy(current);
                current = null;
                return false;
            }

            TakeDimColor(current);
            configure?.Invoke(currentGame);
            currentGame.Completed += OnCompleted;
            closing = false;
            routine = StartCoroutine(SlideInThenBegin(inputGuardSeconds));
            return true;
        }

        // 아래에서 올라오는 동안에는 시작하지 않고, 다 올라온 뒤에 Begin한다. (게이지가 움직이는 걸 놓치지 않게)
        private IEnumerator SlideInThenBegin(float inputGuardSeconds)
        {
            var game = currentGame;
            var rect = (RectTransform)current.transform;
            Vector2 rest = rect.anchoredPosition;
            Vector2 below = rest + Vector2.down * slideDistance;
            rect.anchoredPosition = below;

            yield return UiTween.Animate(slideInDuration, t =>
            {
                if (rect == null) return;
                float e = StackAssemblyView.EaseOutBack(t, slideInOvershoot);
                rect.anchoredPosition = Vector2.LerpUnclamped(below, rest, e);
            });
            if (rect == null || currentGame != game) yield break;
            rect.anchoredPosition = rest;

            if (inputGuardSeconds > 0f)
                foreach (var input in current.GetComponentsInChildren<MiniGameInput>(true))
                    input.BlockFor(inputGuardSeconds);

            routine = null;
            dimRoutine = StartCoroutine(FadeDim(dimColor.a, dimInDuration));   // 다 올라온 뒤 서서히 어두워진다
            game.Begin();
        }

        public void CancelCurrent()
        {
            if (!IsPlaying) return;
            if (routine != null) { StopCoroutine(routine); routine = null; }
            HideDimNow();
            currentGame.Cancel();
            Cleanup();
        }

        // 별까지 다 보여준 뒤 6시 방향으로 내려가고, 다 내려간 다음에 결과를 전달한다.
        private void OnCompleted(MiniGameResult result)
        {
            if (closing) return;
            closing = true;
            routine = StartCoroutine(SlideOutThenReport(result));
        }

        private IEnumerator SlideOutThenReport(MiniGameResult result)
        {
            // 별까지 본 뒤: 배경이 먼저 서서히 꺼지고, 그다음 아래로 내려간다
            if (dimRoutine != null) { StopCoroutine(dimRoutine); dimRoutine = null; }
            if (dim != null && dim.gameObject.activeSelf) yield return FadeDim(0f, dimOutDuration);

            var rect = current != null ? (RectTransform)current.transform : null;
            if (rect != null)
            {
                Vector2 rest = rect.anchoredPosition;
                Vector2 below = rest + Vector2.down * slideDistance;
                yield return UiTween.Animate(slideOutDuration, t =>
                {
                    if (rect == null) return;
                    rect.anchoredPosition = Vector2.Lerp(rest, below, t * t);
                });
            }

            routine = null;
            closing = false;
            Cleanup();
            ResultReady?.Invoke(result);
        }

        private void Cleanup()
        {
            if (currentGame != null) currentGame.Completed -= OnCompleted;
            if (current != null) Destroy(current);
            current = null;
            currentGame = null;
        }
    }
}
