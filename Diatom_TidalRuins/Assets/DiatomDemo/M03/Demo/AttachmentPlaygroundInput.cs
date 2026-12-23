using DiatomDemo.M01;
using DiatomDemo.M02;
using UnityEngine;

#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace DiatomDemo.M03.Demo
{
    public sealed class AttachmentPlaygroundInput : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private FlockGroup group;
        [SerializeField] private FlockTargetAttraction attraction;
        [SerializeField] private SpatialInfluenceField testCurrent;
        [SerializeField] private AttachableSurface[] surfaces;
        [SerializeField] private Transform grabSample;

        private bool debug = true;

        public void ResetGroup()
        {
            attraction.ClearTarget();
            group.ResetSwarm();
        }

        public void ToggleDebug()
        {
            debug = !debug;
            foreach (AttachableSurface surface in surfaces)
            {
                if (surface != null)
                    surface.SetDebugVisible(debug);
            }
        }

#if UNITY_EDITOR
        private Plane dragPlane;
        private Vector3 offset;
        private bool drag;
        private bool rotate;
        private float defaultViewFov;

        private void Awake()
        {
            if (view != null)
                defaultViewFov = view.fieldOfView;
        }

        private void OnDisable()
        {
            if (view != null && !UnityEngine.XR.XRSettings.isDeviceActive)
                view.fieldOfView = defaultViewFov;
        }

        private void Update()
        {
            if (view != null && !UnityEngine.XR.XRSettings.isDeviceActive)
                view.fieldOfView = Mathf.Min(130f, Mathf.Max(defaultViewFov, Camera.HorizontalToVerticalFieldOfView(60f, view.aspect)));

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.gKey.wasPressedThisFrame) ToggleDebug();
                if (keyboard.tKey.wasPressedThisFrame) testCurrent.Toggle();
                if (keyboard.backspaceKey.wasPressedThisFrame) ResetGroup();
            }

            Mouse mouse = Mouse.current;
            if (mouse == null || view == null || !view.enabled)
                return;

            if (mouse.rightButton.wasPressedThisFrame)
                attraction.ClearTarget();

            Vector2 pointer = mouse.position.ReadValue();
            Ray ray = view.ScreenPointToRay(pointer);
            if (mouse.leftButton.wasPressedThisFrame && view.pixelRect.Contains(pointer))
                Begin(ray, keyboard != null && keyboard.rKey.isPressed);

            if (!mouse.leftButton.isPressed)
                drag = false;
            if (!drag)
                return;

            if (rotate)
            {
                Vector2 move = mouse.delta.ReadValue() * 0.45f;
                grabSample.rotation = Quaternion.AngleAxis(move.x, view.transform.up)
                    * Quaternion.AngleAxis(-move.y, view.transform.right) * grabSample.rotation;
            }
            else if (dragPlane.Raycast(ray, out float distance))
                grabSample.position = ray.GetPoint(distance) + offset;
        }

        private void Begin(Ray ray, bool withRotation)
        {
            drag = false;
            if (!Physics.Raycast(ray, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
                return;

            Collider target = hit.collider;
            if (target.TryGetComponent(out AttachmentPlaygroundButton button))
            {
                button.Activate();
                return;
            }
            if (target.TryGetComponent(out SpatialFieldSwitch toggle))
            {
                toggle.Toggle();
                return;
            }
            if (target.GetComponentInParent<AttachmentPlaygroundTarget>() is { } selection)
            {
                selection.Activate();
                return;
            }
            if (grabSample == null || !target.transform.IsChildOf(grabSample))
                return;

            rotate = withRotation;
            dragPlane = new Plane(view.transform.forward, grabSample.position);
            if (dragPlane.Raycast(ray, out float distance))
            {
                offset = grabSample.position - ray.GetPoint(distance);
                drag = true;
            }
        }
#endif
    }
}
