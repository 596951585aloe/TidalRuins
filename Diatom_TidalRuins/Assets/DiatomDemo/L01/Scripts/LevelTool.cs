using DiatomDemo.M02;
using DiatomDemo.M03;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo.L01
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class LevelTool : MonoBehaviour
    {
        [SerializeField] private SpatialInfluenceField field;
        [SerializeField] private AttachableSurface carrier;
        [SerializeField] private Renderer carrierLamp;

        private static readonly int Tint = Shader.PropertyToID("_BaseColor");
        private XRGrabInteractable grab;
        private Rigidbody body;
        private Vector3 home;
        private Quaternion orientation;
        private bool startsOn;
        private bool startsSticky;
        private bool sticky;

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            body = GetComponent<Rigidbody>();
            home = transform.position;
            orientation = transform.rotation;
            startsOn = field != null && field.FieldEnabled;
            startsSticky = carrier != null && carrier.AllowsAttachment;
            SetSticky(startsSticky);
        }

        public void ToggleCarrier() => SetSticky(!sticky);

        private void SetSticky(bool value)
        {
            if (carrier == null)
                return;

            sticky = value;
            carrier.SetAttachmentAllowed(value);
            if (carrierLamp != null)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetColor(Tint, value ? new Color(0.62f, 0.88f, 1f) : new Color(0.24f, 0.27f, 0.34f));
                carrierLamp.SetPropertyBlock(properties);
            }
        }

        public void ReturnHome()
        {
            var manager = grab.interactionManager;
            if (manager != null)
            {
                for (int i = grab.interactorsSelecting.Count - 1; i >= 0; i--)
                    manager.SelectExit(grab.interactorsSelecting[i], grab);
            }

            transform.SetPositionAndRotation(home, orientation);
            if (body != null)
            {
                body.position = home;
                body.rotation = orientation;
            }
            if (field != null)
                field.SetFieldEnabled(startsOn);
            SetSticky(startsSticky);
        }
    }
}
