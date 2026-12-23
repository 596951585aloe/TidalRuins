using UnityEngine;

#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

namespace DiatomDemo.M02
{
    public sealed class SpatialFieldDesktopTool : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Camera preview;
        [SerializeField, Min(0.01f)] private float rotationPerPixel = 0.45f;

#if UNITY_EDITOR
        private SpatialInfluenceField selected;
        private Plane dragPlane;
        private Vector3 dragOffset;
        private bool rotating;
        private bool previewing;
        private bool originalCameraEnabled;
        private float previewVerticalFov;
        private readonly RaycastHit[] previewHits = new RaycastHit[64];

        private void Awake()
        {
            if (view == null)
                view = Camera.main;
            if (preview != null)
                previewVerticalFov = preview.fieldOfView;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (preview != null && keyboard != null && keyboard.f6Key.wasPressedThisFrame)
                SetPreview(!previewing);

            if (previewing)
                FitPreview();

            Camera activeView = previewing ? preview : view;
            Mouse mouse = Mouse.current;
            if (activeView == null || mouse == null)
                return;

            Vector2 position = mouse.position.ReadValue();
            Ray ray = activeView.ScreenPointToRay(position);
            if (mouse.leftButton.wasPressedThisFrame && activeView.pixelRect.Contains(position))
                Begin(activeView, ray, keyboard != null && keyboard.rKey.isPressed);

            if (!mouse.leftButton.isPressed)
                selected = null;

            if (selected == null)
                return;

            if (rotating)
            {
                Vector2 delta = mouse.delta.ReadValue() * rotationPerPixel;
                Transform item = selected.transform;
                item.rotation = Quaternion.AngleAxis(-delta.y, activeView.transform.right)
                    * Quaternion.AngleAxis(delta.x, activeView.transform.up) * item.rotation;
            }
            else if (dragPlane.Raycast(ray, out float distance))
                selected.transform.position = ray.GetPoint(distance) + dragOffset;
        }

        private void SetPreview(bool enabled)
        {
            if (enabled == previewing)
                return;

            if (enabled && view != null)
                originalCameraEnabled = view.enabled;
            if (view != null)
                view.enabled = enabled ? false : originalCameraEnabled;

            previewing = enabled;
            preview.enabled = enabled;
            if (enabled)
                FitPreview();
            selected = null;
        }

        private void FitPreview()
        {
            // Keep all four stations in view even when the Game tab is narrow.
            float needed = Camera.HorizontalToVerticalFieldOfView(73f, preview.aspect);
            preview.fieldOfView = Mathf.Clamp(Mathf.Max(previewVerticalFov, needed), 1f, 145f);
        }

        private void OnDisable()
        {
            if (previewing)
                SetPreview(false);
        }

        private void Begin(Camera activeView, Ray ray, bool rotate)
        {
            selected = null;
            if (!FindFieldHit(ray, out RaycastHit hit))
                return;

            if (hit.collider.TryGetComponent(out SpatialFieldSwitch toggle))
            {
                toggle.Toggle();
                return;
            }

            selected = hit.collider.GetComponentInParent<SpatialInfluenceField>();
            if (selected == null)
                return;

            rotating = rotate;
            dragPlane = new Plane(activeView.transform.forward, selected.transform.position);
            if (dragPlane.Raycast(ray, out float hitDistance))
                dragOffset = selected.transform.position - ray.GetPoint(hitDistance);
        }
        private bool FindFieldHit(Ray ray, out RaycastHit hit)
        {
            if (!previewing)
                return Physics.Raycast(ray, out hit, 18f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            hit = default;
            float nearest = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(ray, previewHits, 18f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = previewHits[i];
                if (candidate.distance >= nearest || !candidate.collider.transform.IsChildOf(transform))
                    continue;
                nearest = candidate.distance;
                hit = candidate;
            }

            return hit.collider != null;
        }
#endif
    }
}
