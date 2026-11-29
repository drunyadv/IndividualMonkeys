using UnityEngine;
using UnityEngine.Events;

namespace OopsAllMonkeys.Adaptive
{
    public sealed class ServicePanel : MonoBehaviour
    {
        [SerializeField, Tooltip("World-space key cap shown when the operator aims here.")] private GameObject keyCap;
        [SerializeField, Tooltip("Single operation performed by this control.")] private UnityEvent onUse;
        [SerializeField, Tooltip("Called when an operator first aims at this control.")] private UnityEvent onInspect;

        public void Focus(bool focused)
        {
            if (keyCap) keyCap.SetActive(focused);
            if (focused) onInspect?.Invoke();
        }

        public void Use()
        {
            if (isActiveAndEnabled) onUse?.Invoke();
        }

        private void OnDisable() => Focus(false);
    }
}
