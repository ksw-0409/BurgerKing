using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BurgerCoop.MiniGames
{
    // 별 결과 연출을 Space로 건너뛰고 닫을 수 있게 감싸는 공용 코루틴.
    // 번/패티/쌓기가 같은 규칙을 쓴다: 연출 중 Space → 최종 별 즉시 표시, 한 번 더 Space → 바로 종료.
    public static class ResultFlow
    {
        // runner: 연출 코루틴을 돌릴 MonoBehaviour, animation: 별 연출, showFinal: 연출 없이 최종 별을 바로 보여주는 함수
        public static IEnumerator PlayStarsSkippable(MonoBehaviour runner, IEnumerator animation, Action showFinal,
                                                     float holdSeconds, float skipGuardSeconds = 0.2f)
        {
            bool animationDone = false;
            Coroutine running = runner.StartCoroutine(RunThenFlag(animation, () => animationDone = true));
            var flow = new ResultSkipFlow(holdSeconds, skipGuardSeconds);

            while (true)
            {
                bool space = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
                flow.Tick(Time.unscaledDeltaTime, space, animationDone);

                if (flow.JustSkipped)
                {
                    if (running != null) runner.StopCoroutine(running);   // 진행 중인 별 연출을 끊고
                    showFinal?.Invoke();                                   // 최종 별 개수를 바로 보여준다
                }

                if (flow.Current == ResultSkipFlow.Phase.Closed) break;
                yield return null;
            }
        }

        private static IEnumerator RunThenFlag(IEnumerator inner, Action done)
        {
            yield return inner;
            done();
        }
    }
}
