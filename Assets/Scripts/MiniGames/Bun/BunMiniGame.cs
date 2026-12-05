using System;
using System.Collections;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    public class BunMiniGame : MonoBehaviour, IMiniGame
    {
        [SerializeField] private BunGaugeSettings settings;
        [SerializeField] private BunGaugeView view;
        [SerializeField] private MiniGameInput input;
        [Tooltip("별 연출이 끝난 뒤 완료 이벤트를 보내기까지의 시간")]
        [SerializeField, Min(0f)] private float resultHoldSeconds = 0.3f;

        private BunGaugeLogic logic;
        private BunLog log;
        private bool running;
        private bool resultPlaying;

        public MiniGameType Type => MiniGameType.Bun;
        public event Action<MiniGameResult> Completed;
        public MiniGameLog Log => log;
        public BunGaugeSettings Settings => settings;   // 호스트가 재현 검증기를 만들 때 읽는다

        public void Begin()
        {
            logic = new BunGaugeLogic(settings.markerSpeed, settings.threeStarHalfWidth,
                settings.twoStarHalfWidth, settings.oneStarHalfWidth, settings.timeLimit);
            log = new BunLog();
            view.ApplySettings(settings);
            view.SetMarker(logic.MarkerPosition);

            resultPlaying = false;
            running = true;
            input.Pressed += OnPressed;
        }

        public void Cancel()
        {
            StopAllCoroutines();
            Stop();
        }

        private void Update()
        {
            if (!running || resultPlaying) return;

            logic.Tick(Time.deltaTime);
            view.SetMarker(logic.MarkerPosition);
            if (logic.IsFinished) StartCoroutine(ResultRoutine());   // 시간 초과
        }

        private void OnPressed()
        {
            if (!running || resultPlaying) return;
            log.PressTime = logic.Elapsed;
            logic.Press();
            StartCoroutine(ResultRoutine());
        }

        private IEnumerator ResultRoutine()
        {
            resultPlaying = true;
            input.Pressed -= OnPressed;

            int stars = logic.Result.stars;
            yield return view.PlayCut(logic.MarkerPosition);

            // 별이 뜨는 동안 Space → 연출 건너뛰고 최종 별 표시, 한 번 더 Space → 바로 닫기
            yield return ResultFlow.PlayStarsSkippable(this, view.PlayStars(stars),
                () => view.ShowStarsInstant(stars), resultHoldSeconds);

            var result = logic.Result;
            result.log = log;
            Stop();
            Completed?.Invoke(result);
        }

        private void Stop()
        {
            running = false;
            if (input != null) input.Pressed -= OnPressed;
        }

        private void OnDestroy() => Stop();
    }
}
