using System;
using System.Collections;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // 재료 손질: 별이 없는 병목 장치. 도마 위 통짜 채소를 Space 연타로 다진다.
    // 누를 때마다 칼이 내려찍고 채소가 점점 잘게 쪼개지며, 1인분을 다 다지면 끝난다.
    public class PrepChopMiniGame : MonoBehaviour, IMiniGame
    {
        [SerializeField] private PrepChopSettings settings;
        [SerializeField] private PrepChopView view;
        [SerializeField] private MiniGameInput input;

        private const int ServingsPerChop = 1;   // 들고 온 야채 하나가 1인분이다

        private PrepChopLogic logic;
        private bool running;
        private bool finishing;

        public MiniGameType Type => MiniGameType.Prep;
        public event Action<MiniGameResult> Completed;

        public float Progress01 => logic != null ? logic.Progress01 : 0f;

        public void Begin()
        {
            logic = new PrepChopLogic(settings.pressesPerServing);

            view.Setup();
            view.SetChop(logic.Progress01);

            finishing = false;
            running = true;
            input.Pressed += OnPressed;
        }

        // 완료 이벤트 없이 멈춘다. 다 다지기 전이므로 인정되는 인분은 없다.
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
            view.SetChop(logic.Progress01);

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
            Completed?.Invoke(new MiniGameResult(MiniGameType.Prep, 0, 1f, ServingsPerChop));
        }

        private void Unsubscribe()
        {
            if (input != null) input.Pressed -= OnPressed;
        }

        private void OnDestroy() => Unsubscribe();
    }
}
