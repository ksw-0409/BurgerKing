using System;

namespace BurgerCoop.MiniGames
{
    public interface IMiniGame
    {
        MiniGameType Type { get; }
        event Action<MiniGameResult> Completed;

        void Begin();
        void Cancel();
    }
}
