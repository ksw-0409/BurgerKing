using System;
using System.Collections;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    public class PattyMiniGame : MonoBehaviour, IMiniGame
    {
        [SerializeField] private PattyGrillSettings settings;
        [SerializeField] private PattyGrillView view;
        [SerializeField] private MiniGameInput input;
        [Tooltip("켜면 아래 시드로 항상 같은 성공 구간/게이지 위치가 나온다 (테스트/동기화용)")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int fixedSeed = 1234;

        private PattyGrillLogic logic;
        private PattyLog log;
        private bool pressRequested;
        private int seedOverride;
        private bool hasSeedOverride;
        private PattyDoneness donenessOverride;
        private bool hasDonenessOverride;

        public MiniGameType Type => MiniGameType.Patty;
        public event Action<MiniGameResult> Completed;
        public MiniGameLog Log => log;
        public PattyGrillSettings Settings => settings;   // 호스트가 재현 검증기를 만들 때 읽는다

        // 서버가 정해준 시드를 쓰고 싶을 때 Begin 전에 호출한다.
        public void SetSeed(int seed)
        {
            seedOverride = seed;
            hasSeedOverride = true;
        }

        // 주문 레시피의 굽기. Begin 전에 호출한다. 레어 1번 / 미디엄 2번 / 웰던 3번 굽는다.
        public void SetDoneness(PattyDoneness doneness)
        {
            donenessOverride = doneness;
            hasDonenessOverride = true;
        }

        private int Rounds => hasDonenessOverride ? PattyDonenessInfo.Rounds(donenessOverride) : settings.rounds;

        public void Begin()
        {
            int seed = hasSeedOverride ? seedOverride
                     : useFixedSeed ? fixedSeed
                     : Environment.TickCount;

            logic = new PattyGrillLogic(Rounds, settings.baseAngularSpeed,
                settings.speedMultiplierPerRound, settings.zoneHalfWidth, settings.perfectHalfWidth,
                settings.minZoneStartAngle, settings.endMargin, seed);
            log = new PattyLog();

            view.ResetAll(Rounds);
            pressRequested = false;
            input.Pressed += OnPressed;
            StartCoroutine(Flow());
        }

        public void Cancel()
        {
            StopAllCoroutines();
            Unsubscribe();
        }

        private void OnPressed()
        {
            if (logic != null && logic.IsRoundActive) pressRequested = true;
        }

        private IEnumerator Flow()
        {
            while (!logic.IsFinished)
            {
                // 라운드 사이에는 게이지를 숨기고 잠시 쉰다. 이 동안의 입력은 무시된다.
                view.HideGauge();
                yield return new WaitForSeconds(settings.preRoundDelay);

                logic.BeginRound();
                pressRequested = false;
                yield return view.ShowGauge(logic.ZoneStart, logic.ZoneEnd, logic.PerfectHalfWidth,
                                            logic.GaugeAngle01, logic.GaugeRadius01);
                pressRequested = false;   // 등장 연출 중에 눌린 입력은 버린다

                float roundTime = 0f;   // 이 라운드에서 Logic에 들어간 시간
                bool pressed = false;
                while (logic.IsRoundActive)
                {
                    if (pressRequested)
                    {
                        pressRequested = false;
                        pressed = true;
                        log.PressTimes.Add(roundTime);
                        logic.Press();
                    }
                    else
                    {
                        logic.Tick(Time.deltaTime);
                        roundTime += Time.deltaTime;
                    }
                    view.SetNeedle(logic.NeedleAngle);
                    yield return null;
                }
                if (!pressed) log.PressTimes.Add(MiniGameLog.NoPress);   // 한 바퀴 돌아 탔다

                view.HideGauge();
                GetSideStatus(logic.RoundIndex, out float progress, out bool burnt);
                yield return view.PlayOutcome(logic.RoundIndex, logic.LastOutcome, view.LookOf(progress, burnt));

                if (IsFlipRound(logic.RoundIndex))
                    yield return view.PlayFlip(view.LookOf(0f, false));   // 반대쪽 면은 다시 생고기

                yield return new WaitForSeconds(settings.roundGap);
            }

            Unsubscribe();

            // 별이 뜨는 동안 Space → 연출 건너뛰고 최종 별 표시, 한 번 더 Space → 바로 닫기
            int stars = logic.Stars;
            yield return ResultFlow.PlayStarsSkippable(this, view.PlayStars(stars),
                () => view.ShowStarsInstant(stars), settings.resultHold);

            var result = logic.GetResult();
            result.log = log;
            Completed?.Invoke(result);
        }

        // 마지막 라운드 직전에 뒤집는다 (레어 = 안 뒤집음, 미디엄 = 1라운드 후, 웰던 = 2라운드 후).
        // 뒤집은 뒤에는 반대쪽 면이 다시 생고기 상태로 시작한다.
        private int FlipAfterRound => Rounds - 1;

        private bool FlipEnabled => FlipAfterRound > 0;

        private bool IsFlipRound(int roundIndex) => FlipEnabled && roundIndex == FlipAfterRound - 1;

        // 현재 면에서 지금까지 성공한 비율(익은 정도)과 탄 라운드가 있는지 계산한다.
        private void GetSideStatus(int roundIndex, out float progress, out bool burnt)
        {
            int sideStart = 0;
            int sideEnd = Rounds;
            if (FlipEnabled)
            {
                if (roundIndex < FlipAfterRound) sideEnd = FlipAfterRound;
                else sideStart = FlipAfterRound;
            }

            int successes = 0;
            burnt = false;
            for (int i = sideStart; i <= roundIndex; i++)
            {
                var o = logic.GetOutcome(i);
                if (o == PattyRoundOutcome.Success || o == PattyRoundOutcome.Perfect) successes++;
                else if (o == PattyRoundOutcome.Burnt) burnt = true;
            }
            progress = (float)successes / Mathf.Max(1, sideEnd - sideStart);
        }

        private void Unsubscribe()
        {
            if (input != null) input.Pressed -= OnPressed;
        }

        private void OnDestroy() => Unsubscribe();
    }
}
