using UnityEngine;
using UnityEngine.EventSystems;

namespace Rpg.Runtime
{
    internal sealed class RpgActionMenuCancelHandler : MonoBehaviour, ICancelHandler
    {
        private System.Action cancel;
        public void Initialize(System.Action callback) => cancel = callback;
        public void OnCancel(BaseEventData eventData)
        {
            eventData.Use();
            cancel?.Invoke();
        }
    }
}
