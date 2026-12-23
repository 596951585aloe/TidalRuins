using DiatomDemo.M01;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo.M03.Demo
{
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class AttachmentPlaygroundTarget : MonoBehaviour
    {
        [SerializeField] private FlockTargetAttraction attraction;
        [SerializeField] private Collider target;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Color idleColor = new(0.21f, 0.43f, 0.52f);
        [SerializeField] private Color hoverColor = new(0.24f, 0.71f, 0.85f);
        [SerializeField] private Color selectedColor = new(0.31f, 0.95f, 0.74f);

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock properties;
        private XRSimpleInteractable interactable;
        private int previous = -1;

        private void Awake()
        {
            interactable = GetComponent<XRSimpleInteractable>();
            properties = new MaterialPropertyBlock();
        }

        private void OnEnable() => interactable.selectEntered.AddListener(OnSelected);
        private void OnDisable() => interactable.selectEntered.RemoveListener(OnSelected);

        public void Activate() => attraction.ToggleTarget(target);
        private void OnSelected(SelectEnterEventArgs _) => Activate();

        private void LateUpdate()
        {
            int state = attraction.CurrentTarget == target ? 2 : interactable.isHovered ? 1 : 0;
            if (state == previous)
                return;

            previous = state;
            indicator.GetPropertyBlock(properties);
            properties.SetColor(BaseColor, state == 2 ? selectedColor : state == 1 ? hoverColor : idleColor);
            indicator.SetPropertyBlock(properties);
        }
    }
}
