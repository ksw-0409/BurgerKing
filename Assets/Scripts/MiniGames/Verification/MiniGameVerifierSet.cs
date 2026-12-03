using System.Collections.Generic;

namespace BurgerCoop.MiniGames
{
    // 시간 창: 기록이 말하는 플레이 시간(play)과 호스트 시계로 흐른 시간(elapsed)이 맞는지 본다.
    // play > elapsed: 세션이 열리기 전부터 플레이했다는 뜻이라 불가능하다 (왕복 지연은 elapsed에 이미 들어 있다).
    // elapsed - play가 너무 크면: 결과를 정해 두고 나중에 시각을 골라 적었을 수 있다. 연출과 지연 몫만 봐준다.
    public struct TimeWindow
    {
        public float BaseOverhead;       // 등장, 결과 연출, 퇴장, 왕복 지연
        public float OverheadPerRound;   // 라운드 사이 연출 (패티)

        public TimeWindow(float baseOverhead, float overheadPerRound)
        {
            BaseOverhead = baseOverhead;
            OverheadPerRound = overheadPerRound;
        }

        // 위반이면 사유, 아니면 null
        public string Check(double elapsed, float play, int rounds)
        {
            if (play > elapsed) return "PLAYED LONGER THAN THE SESSION";
            if (elapsed - play > BaseOverhead + rounds * OverheadPerRound) return "RESULT ARRIVED TOO LATE";
            return null;
        }
    }

    // 미니게임 종류별 검증기 묶음. 호스트가 비호스트의 결과를 판정할 때 KitchenRules가 쓴다.
    public class MiniGameVerifierSet
    {
        private readonly Dictionary<MiniGameType, IMiniGameVerifier> verifiers = new Dictionary<MiniGameType, IMiniGameVerifier>();
        private readonly TimeWindow window;

        public MiniGameVerifierSet(TimeWindow window)
        {
            this.window = window;
        }

        public MiniGameVerifierSet Add(MiniGameType type, IMiniGameVerifier verifier)
        {
            verifiers[type] = verifier;
            return this;
        }

        // 기록 형식, 재현, 시간 창을 차례로 본다. 통과하면 호스트가 계산한 값을 주장과 비교한다.
        public VerifyResult Verify(MiniGameType type, MiniGameLog log, VerifyContext context)
        {
            if (log == null) return Reject("NO INPUT LOG", VerifyFault.BrokenLog, context);
            if (log.Type != type || !verifiers.TryGetValue(type, out IMiniGameVerifier verifier))
                return Reject("WRONG LOG TYPE", VerifyFault.BrokenLog, context);

            ReplayResult replay = verifier.Replay(log, context);
            if (!replay.Valid) return Reject(replay.Error, replay.Fault, context);

            string late = window.Check(context.Elapsed, replay.PlaySeconds, replay.Rounds);
            if (late != null) return Reject(late, VerifyFault.Timing, context, replay.PlaySeconds);

            bool same = replay.Stars == context.ClaimedStars && replay.Value == context.ClaimedValue;
            return new VerifyResult
            {
                Verdict = same ? VerifyVerdict.Accepted : VerifyVerdict.Corrected,
                // 정상 클라이언트는 같은 Logic으로 계산하므로 주장이 다르면 조작으로 본다
                Fault = same ? VerifyFault.None : VerifyFault.Tampered,
                Stars = replay.Stars,
                Value = replay.Value,
                Reason = same ? null : "CLAIM DIFFERS FROM REPLAY",
                PlaySeconds = replay.PlaySeconds,
                Elapsed = context.Elapsed,
            };
        }

        private static VerifyResult Reject(string reason, VerifyFault fault, VerifyContext context, float play = 0f) => new VerifyResult
        {
            Verdict = VerifyVerdict.Rejected,
            Fault = fault,
            Reason = reason,
            PlaySeconds = play,
            Elapsed = context.Elapsed,
        };
    }
}
