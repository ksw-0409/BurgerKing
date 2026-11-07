namespace BurgerCoop.Kitchen
{
    // 들고 있는 물건을 가져갈 곳. DestinationOutline이 이것을 보고 초록 테두리를 띄울지 정한다.
    public interface IItemDestination
    {
        // 이 물건을 들고 오면 여기서 쓸 수 있는가
        bool Accepts(CarryItem held);

        // 전달대처럼 목적지로 가는 길에 거쳐 가는 자리인가. 목적지가 벽 건너편일 때만 띄운다.
        bool IsRelay { get; }
    }
}
