using DiatomDemo.M02;
using UnityEngine;

#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine.XR;
#endif

namespace DiatomDemo.L01
{
    public sealed class LevelDesktopControls : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Transform rig;
        [SerializeField] private Transform pitchPivot;
        [SerializeField] private CharacterController controller;
        [SerializeField] private LevelDebug debug;
        [SerializeField] private float speed = 2.35f;
        [SerializeField] private float lookSpeed = 0.18f;

#if UNITY_EDITOR
        private Quaternion basePitch;
        private LevelTool held;
        private Vector3 dragOffset;
        private float grabDepth;
        private float pitch;
        private float normalFov;
        private bool rotate;

        private void Awake()
        {
            basePitch = pitchPivot.localRotation;
            normalFov = view.fieldOfView;
        }

        private void Update()
        {
            if (XRSettings.isDeviceActive)
                return;

            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            view.fieldOfView = Mathf.Min(135f, Mathf.Max(normalFov, Camera.HorizontalToVerticalFieldOfView(65f, view.aspect)));
            if (keys != null)
            {
                float side = (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
                float forward = (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
                controller.Move(Vector3.ClampMagnitude(rig.right * side + rig.forward * forward, 1f) * (speed * Time.deltaTime)
                    + Vector3.down * (1.8f * Time.deltaTime));
                if (keys.gKey.wasPressedThisFrame)
                    debug.Toggle();
            }

            if (mouse == null)
                return;

            Vector2 delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed)
            {
                rig.Rotate(0f, delta.x * lookSpeed, 0f);
                pitch = Mathf.Clamp(pitch - delta.y * lookSpeed, -75f, 75f);
                pitchPivot.localRotation = basePitch * Quaternion.Euler(pitch, 0f, 0f);
            }

            Vector2 point = mouse.position.ReadValue();
            Ray ray = view.ScreenPointToRay(point);
            if (mouse.leftButton.wasPressedThisFrame && view.pixelRect.Contains(point))
                Begin(ray, keys != null && keys.rKey.isPressed);

            if (!mouse.leftButton.isPressed)
                held = null;
            if (held == null)
                return;

            if (rotate)
            {
                held.transform.rotation = Quaternion.AngleAxis(delta.x * 0.48f, view.transform.up)
                    * Quaternion.AngleAxis(-delta.y * 0.48f, view.transform.right) * held.transform.rotation;
            }
            else
            {
                grabDepth = Mathf.Clamp(grabDepth + mouse.scroll.ReadValue().y * 0.0035f, 0.40f, 9f);
                held.transform.position = ray.GetPoint(grabDepth) + dragOffset;
            }
        }

        private void Begin(Ray ray, bool withRotation)
        {
            held = null;
            if (!Physics.Raycast(ray, out RaycastHit hit, 11f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;

            if (hit.collider.TryGetComponent(out LevelButton button))
                button.Press();
            else if (hit.collider.TryGetComponent(out SpatialFieldSwitch toggle))
                toggle.Toggle();
            else
            {
                held = hit.collider.GetComponentInParent<LevelTool>();
                if (held == null)
                    return;
                rotate = withRotation;
                grabDepth = hit.distance;
                dragOffset = held.transform.position - hit.point;
            }
        }
#endif
    }
}
