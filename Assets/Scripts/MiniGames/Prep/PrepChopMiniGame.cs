using System;
using System.Collections;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // 재료 손질: 별이 없는 병목 장치. 도마 위 통짜 채소를 Space 연타로 다진다.
    // 누를 때마다 칼이 내려찍고 채소가 점점 잘게 쪼개지며, 정한 인분을 다 다지면 끝난다.
    public class PrepChopMiniGame : MonoBehaviour, IMiniGame
    {
        [SerializeField] private PrepChopSettings settings;
        [SerializeField] private PrepChopView view;
        [SerializeField] private MiniGameInput input;

        private PrepChopLogic logic;
        private int injectedServings;
        private bool running;
        private bool finishing;

        public MiniGameType Type => MiniGameType.Prep;
        public event Action<MiniGameResult> Completed;

        // 진행도가 바뀔 때마다 (진행도 0~1, 다 다진 인분 수). 메인씬/서버가 도마 게이지를 동기화할 때 구독한다.
        public event Action<float, int> ProgressChanged;

        public float Progress01 => logic != null ? logic.Progress01 : 0f;
        public int ServingsDone => logic != null ? logic.ServingsDone : 0;

        // 다질 인분 수 (보통 손질 게이지의 빈 칸 수). Begin 전에 호출한다. (안 부르면 설정의 기본값)
        public void SetServings(int servings) => injectedServings = servings;

        public void Begin()
        {
            int servings = injectedServings > 0 ? injectedServings : settings.defaultServings;
            logic = new PrepChopLogic(servings, settings.pressesPerServing);

            view.Setup();
            view.SetChop(logic.Progress01, logic.ServingsDone, logic.Servings);

            finishing = false;
            running = true;
            input.Pressed += OnPressed;

            if (logic.IsFinished) StartCoroutine(FinishRoutine());   // 다질 게 없으면 바로 끝
        }

        // 완료 이벤트 없이 멈춘다. 진행도는 ServingsDone으로 읽어 갈 수 있다.
        public void Cancel()
        {
            StopAllCoroutines();
            running = false;
            Unsubscribe();
        }

        private void OnPressed()
        {
            if (!running || finishing || !logic.Press()) return;

            view.PlayChop(logic.Presses);
            view.SetChop(logic.Progress01, logic.ServingsDone, logic.Servings);
            ProgressChanged?.Invoke(logic.Progress01, logic.ServingsDone);

            if (logic.IsFinished) StartCoroutine(FinishRoutine());
        }

        private IEnumerator FinishRoutine()
        {
            if (finishing) yield break;
            finishing = true;
            running = false;
            Unsubscribe();

            yield return view.PlayFinish();
            yield return new WaitForSeconds(settings.finishHold);
            Completed?.Invoke(new MiniGameResult(MiniGameType.Prep, 0, 1f, logic.Servings));
        }

        private void Unsubscribe()
        {
            if (input != null) input.Pressed -= OnPressed;
        }

        private void OnDestroy() => Unsubscribe();
    }
}
