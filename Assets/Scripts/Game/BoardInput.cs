using UnityEngine;
using UnityEngine.EventSystems;

namespace LineBattle.Game
{
    /// <summary>盤面上のマウス操作を受けて画面（バトル・スコアアタック）に渡す。押した所が始点、離した所が終点。</summary>
    public sealed class BoardInput : MonoBehaviour,
        IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public PuzzleScreen Owner;

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Owner.BeginLine(eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Owner.UpdateLine(eventData.position);
        }

        // 盤面の外で離しても、押したオブジェクト（ここ）に PointerUp が届く。
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Owner.EndLine(eventData.position);
        }
    }
}
