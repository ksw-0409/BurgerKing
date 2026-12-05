using System;

namespace BurgerCoop.MiniGames
{
    public interface IMiniGame
    {
        MiniGameType Type { get; }
        event Action<MiniGameResult> Completed;
        // Logic에 들어간 입력 기록. 비호스트는 결과와 함께 보내 호스트가 다시 계산하게 한다.
        MiniGameLog Log { get; }

        void Begin();
        void Cancel();
    }
}
