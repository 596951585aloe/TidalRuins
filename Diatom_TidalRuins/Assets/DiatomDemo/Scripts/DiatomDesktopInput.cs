using UnityEngine;

#if UNITY_EDITOR
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
#endif

namespace DiatomDemo
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DiatomSwarm))]
    public sealed class DiatomDesktopInput : MonoBehaviour
    {
        [SerializeField] private Camera pointerCamera;
        [SerializeField, Min(0.1f)] private float pointerDistance = 12f;

#if UNITY_EDITOR
        private DiatomSwarm swarm;
        private DiatomTarget pointerTarget;

        private void Awake()
        {
            swarm = GetComponent<DiatomSwarm>();
            if (pointerCamera == null)
                pointerCamera = Camera.main;
        }

        public void SetCamera(Camera view)
        {
            pointerCamera = view;
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || pointerCamera == null || !pointerCamera.isActiveAndEnabled)
            {
                Highlight(null);
                return;
            }

            DiatomTarget hovered = null;
            Vector2 position = mouse.position.ReadValue();
            bool onUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!onUi && pointerCamera.pixelRect.Contains(position))
            {
                Ray ray = pointerCamera.ScreenPointToRay(position);
                if (Physics.Raycast(ray, out RaycastHit hit, pointerDistance, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                    hit.collider.TryGetComponent(out hovered);
            }
            Highlight(hovered);

            if (mouse.rightButton.wasPressedThisFrame)
                swarm.Release();
            else if (pointerTarget != null && mouse.leftButton.wasPressedThisFrame)
                pointerTarget.Select();
        }

        private void Highlight(DiatomTarget target)
        {
            if (pointerTarget == target)
                return;

            if (pointerTarget != null)
                pointerTarget.SetPointerHovered(false);
            pointerTarget = target;
            if (pointerTarget != null)
                pointerTarget.SetPointerHovered(true);
        }

        private void OnDisable()
        {
            Highlight(null);
        }
#endif
    }
}
