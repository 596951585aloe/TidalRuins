using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo.L01
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class LevelButton : MonoBehaviour
    {
        [SerializeField] private UnityEvent action = new();
        private XRSimpleInteractable select;
        public UnityEvent Action => action;
        public void Press() => action.Invoke();

        private void Awake() => select = GetComponent<XRSimpleInteractable>();
        private void OnEnable() => select.selectEntered.AddListener(OnSelect);
        private void OnDisable() => select.selectEntered.RemoveListener(OnSelect);
        private void OnSelect(SelectEnterEventArgs _) => Press();
    }
}
