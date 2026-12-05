namespace BurgerCoop.Core
{
    // 화면 좌상단 메시지 HUD에 띄울 시스템 알림의 종류. Unity에 의존하지 않는다.
    // 네트워크로는 문구 대신 이 값(byte)만 보내, 문구를 바꿔도 메시지 형식이 그대로다.
    public enum AlertKind : byte
    {
        PlayerDisconnected = 0,   // 비호스트가 나갔다 (호스트 화면)
        MiniGameError = 1,        // 시간이 맞지 않거나 기록이 깨져 미니게임 결과를 반영하지 않았다
        AbnormalAccess = 2,       // 조작된 결과나 패킷을 감지했다
    }
}
