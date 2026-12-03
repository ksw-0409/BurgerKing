using BurgerCoop.Core;

namespace BurgerCoop.Kitchen
{
    // 메시지 HUD에 보여줄 알림 문구. 문구는 여기서만 정한다.
    public static class AlertTexts
    {
        public const string PlayerDisconnected = "플레이어와의 연결이 끊겼습니다.";
        public const string MiniGameError = "미니게임 중 오류가 발생했습니다.";
        public const string AbnormalAccess = "비정상적인 접근이 감지되었습니다.";

        public static string Of(AlertKind kind)
        {
            switch (kind)
            {
                case AlertKind.PlayerDisconnected: return PlayerDisconnected;
                case AlertKind.MiniGameError: return MiniGameError;
                case AlertKind.AbnormalAccess: return AbnormalAccess;
                default: return null;
            }
        }
    }
}
