using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo.M03.Demo
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class AttachmentPlaygroundButton : MonoBehaviour
    {
        [SerializeField] private UnityEvent action = new();
        private XRSimpleInteractable interactable;

        public UnityEvent Action => action;
        public void Activate() => action.Invoke();

        private void Awake() => interactable = GetComponent<XRSimpleInteractable>();
        private void OnEnable() => interactable.selectEntered.AddListener(OnSelected);
        private void OnDisable() => interactable.selectEntered.RemoveListener(OnSelected);
        private void OnSelected(SelectEnterEventArgs _) => Activate();
    }
}
