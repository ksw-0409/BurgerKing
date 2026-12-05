namespace BurgerCoop.Core
{
    // 호스트가 상대 플레이어에 대해 기억하는 값. 상대가 나갔다 다시 들어오면 이 자리 근처에 놓는다.
    // 손의 물건은 주방 상태(KitchenState)에 있어 나가도 남고, 재접속 때 스냅샷으로 돌아가므로 여기에 두지 않는다.
    public class PlayerSlotRecord
    {
        public float X { get; private set; }
        public float Y { get; private set; }

        public void SetPosition(float x, float y)
        {
            X = x;
            Y = y;
        }
    }
}
