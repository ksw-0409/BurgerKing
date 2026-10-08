using UnityEngine;
using UnityEngine.UI;

namespace BurgerCoop.MiniGames
{
    // 주문서 한 줄. body에 재료 스프라이트/색, mark에 일치 여부 표시.
    public class StackRecipeRow : MonoBehaviour
    {
        [SerializeField] private Image body;
        [SerializeField] private Image mark;

        public void Setup(Sprite sprite, Color color)
        {
            body.sprite = sprite;
            body.color = color;
            SetState(RowState.Pending);
        }

        public void SetState(RowState state, Color pending, Color match, Color mismatch)
        {
            switch (state)
            {
                case RowState.Match: mark.color = match; break;
                case RowState.Mismatch: mark.color = mismatch; break;
                default: mark.color = pending; break;
            }
        }

        // 기본 색으로 상태를 표시한다.
        public void SetState(RowState state) =>
            SetState(state, new Color(1f, 1f, 1f, 0.25f), new Color(0.3f, 0.85f, 0.3f, 1f), new Color(0.9f, 0.2f, 0.2f, 1f));

        public enum RowState { Pending, Match, Mismatch }
    }
}
