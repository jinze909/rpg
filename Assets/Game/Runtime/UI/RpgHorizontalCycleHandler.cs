using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    /// <summary>
    /// Left and right on a focused button cycle a choice (for example the
    /// attack target) instead of moving focus. Use with a vertical-only
    /// navigation mode so up and down still move between commands.
    /// </summary>
    internal sealed class RpgHorizontalCycleHandler : MonoBehaviour, IMoveHandler
    {
        private System.Action<int> cycle;

        public void Initialize(System.Action<int> callback) => cycle = callback;

        public void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left)
                cycle?.Invoke(-1);
            else if (eventData.moveDir == MoveDirection.Right)
                cycle?.Invoke(1);
        }
    }
}
