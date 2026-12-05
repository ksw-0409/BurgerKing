using System;

namespace BurgerCoop.MiniGames
{
    // 서버로 전송할 미니게임 결과. 값 타입만 사용해 직렬화하기 쉽게 유지한다.
    [Serializable]
    public struct MiniGameResult
    {
        public MiniGameType type;
        public int stars;        // 0~3
        public float accuracy;   // 0~1, 1이 정중앙
        public int value;        // 미니게임별 추가 값 (설거지: 닦은 접시 수). 안 쓰면 0
        [NonSerialized] public MiniGameLog log;   // 결과를 낸 입력 기록. 호스트가 재현 검증에 쓴다

        public MiniGameResult(MiniGameType type, int stars, float accuracy, int value = 0, MiniGameLog log = null)
        {
            this.type = type;
            this.stars = stars;
            this.accuracy = accuracy;
            this.value = value;
            this.log = log;
        }

        public override string ToString() =>
            value != 0 ? $"{type} stars={stars} accuracy={accuracy:0.00} value={value}"
                       : $"{type} stars={stars} accuracy={accuracy:0.00}";
    }
}
