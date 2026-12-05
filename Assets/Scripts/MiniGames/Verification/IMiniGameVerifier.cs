using System.Collections.Generic;

namespace BurgerCoop.MiniGames
{
    // 호스트만 아는 값. 클라이언트가 보낸 기록 외에 재현에 필요한 것은 모두 여기서 온다.
    public struct VerifyContext
    {
        public IReadOnlyList<IngredientType> Recipe;   // 쌓기: 주문 레시피
        public int PattyRounds;                        // 패티: 주문의 굽기 (라운드 수)
        public int Seed;                               // 패티: 세션을 열 때 호스트가 정한 시드
        public int Amount;                             // 손질: 다질 인분 수, 설거지: 손에서 가져간 접시 수
        public double Elapsed;                         // 세션을 연 뒤 결과가 도착하기까지 호스트 시계로 흐른 시간
        public int ClaimedStars;                       // 클라이언트가 주장한 값. 경계 오차 허용 판단에만 쓴다
        public int ClaimedValue;
    }

    // 기록을 Logic으로 다시 돌린 결과. 시간 창 검사는 묶음(MiniGameVerifierSet)이 한다.
    public struct ReplayResult
    {
        public bool Valid;
        public string Error;
        public int Stars;
        public int Value;
        public float PlaySeconds;   // 기록이 말하는 플레이 시간
        public int Rounds;          // 연출 시간 여유를 라운드 수만큼 준다
        public VerifyFault Fault;   // Valid가 아닐 때 그 까닭의 종류

        // 기록은 읽히지만 값이 불가능하다 (정상 클라이언트는 만들 수 없다)
        public static ReplayResult Invalid(string error) => new ReplayResult { Error = error, Fault = VerifyFault.Tampered };

        // 기록의 종류나 형식이 맞지 않는다
        public static ReplayResult Broken(string error) => new ReplayResult { Error = error, Fault = VerifyFault.BrokenLog };

        public static ReplayResult Ok(int stars, int value, float playSeconds, int rounds = 1) => new ReplayResult
        {
            Valid = true, Stars = stars, Value = value, PlaySeconds = playSeconds, Rounds = rounds,
        };
    }

    // 미니게임 하나의 입력 기록을 재현한다. Unity에 의존하지 않는다.
    public interface IMiniGameVerifier
    {
        ReplayResult Replay(MiniGameLog log, VerifyContext context);
    }

    public enum VerifyVerdict
    {
        Accepted = 0,    // 재현 결과가 주장과 같다
        Corrected = 1,   // 기록은 정상이지만 주장이 다르다. 호스트 값을 쓴다
        Rejected = 2,    // 불가능한 기록. 결과를 적용하지 않는다
    }

    // 결과를 그대로 받지 않은 까닭의 종류. 화면 알림(미니게임 오류, 비정상 접근)을 고르는 데 쓴다.
    public enum VerifyFault
    {
        None = 0,
        Timing = 1,      // 시간 창 위반
        BrokenLog = 2,   // 기록이 없거나, 종류가 다르거나, 형식이 깨졌다
        Tampered = 3,    // 값이 불가능한 기록이거나, 주장이 재현 결과와 다르다
    }

    public struct VerifyResult
    {
        public VerifyVerdict Verdict;
        public VerifyFault Fault;
        public int Stars;
        public int Value;
        public string Reason;
        public float PlaySeconds;   // 시간 창 기본값 보정용 로그에 쓴다
        public double Elapsed;

        public bool IsApplied => Verdict != VerifyVerdict.Rejected;
    }

    internal static class VerifyMath
    {
        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
