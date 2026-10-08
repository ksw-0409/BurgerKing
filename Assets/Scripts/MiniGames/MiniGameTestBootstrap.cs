using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // 단독 테스트 씬용. 시작하면 지정한 프리팹을 실행하고, 끝나면 결과를 로그로 남긴 뒤 다시 시작한다.
    public class MiniGameTestBootstrap : MonoBehaviour
    {
        [SerializeField] private MiniGameHost host;
        [SerializeField] private GameObject miniGamePrefab;
        [SerializeField] private bool loop = true;

        private void OnEnable() => host.ResultReady += OnResult;
        private void OnDisable() => host.ResultReady -= OnResult;

        private void Start() => host.Play(miniGamePrefab);

        private void OnResult(MiniGameResult result)
        {
            Debug.Log($"[MiniGame] 결과: {result}");
            if (loop) host.Play(miniGamePrefab);
        }
    }
}
