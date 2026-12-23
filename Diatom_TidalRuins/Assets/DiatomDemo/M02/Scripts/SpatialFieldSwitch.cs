using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo.M02
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class SpatialFieldSwitch : MonoBehaviour
    {
        [SerializeField] private SpatialInfluenceField field;

        private XRSimpleInteractable interactable;

        private void Awake() => interactable = GetComponent<XRSimpleInteractable>();
        private void OnEnable() => interactable.selectEntered.AddListener(OnSelected);
        private void OnDisable() => interactable.selectEntered.RemoveListener(OnSelected);

        private void OnSelected(SelectEnterEventArgs _) => Toggle();
        public void Toggle() => field.Toggle();
    }
}
