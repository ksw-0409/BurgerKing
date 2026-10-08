using System;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // Canvas 위에 미니게임 프리팹을 띄우고 결과를 전달한다.
    // 나중에 네트워크 레이어는 ResultReady만 구독해 서버로 보내면 된다.
    public class MiniGameHost : MonoBehaviour
    {
        [SerializeField] private RectTransform container;

        private GameObject current;
        private IMiniGame currentGame;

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

            if (inputGuardSeconds > 0f)
                foreach (var input in current.GetComponentsInChildren<MiniGameInput>(true))
                    input.BlockFor(inputGuardSeconds);

            configure?.Invoke(currentGame);
            currentGame.Completed += OnCompleted;
            currentGame.Begin();
            return true;
        }

        public void CancelCurrent()
        {
            if (!IsPlaying) return;
            currentGame.Cancel();
            Cleanup();
        }

        private void OnCompleted(MiniGameResult result)
        {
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
