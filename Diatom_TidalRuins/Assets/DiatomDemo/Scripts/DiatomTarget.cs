using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(MeshRenderer), typeof(XRSimpleInteractable))]
    public sealed class DiatomTarget : MonoBehaviour
    {
        [SerializeField] private DiatomSwarm swarm;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color HoverColor = new Color(0.40f, 1f, 1f);
        private static readonly Color SelectedColor = new Color(0.42f, 0.94f, 0.68f);

        private BoxCollider box;
        private MeshRenderer meshRenderer;
        private XRSimpleInteractable interactable;
        private MaterialPropertyBlock properties;
        private Vector3 normalScale;
        private bool pointerHovered;
        private int colorProperty;
        private int previousFeedback = -1;

        private void Awake()
        {
            box = GetComponent<BoxCollider>();
            meshRenderer = GetComponent<MeshRenderer>();
            interactable = GetComponent<XRSimpleInteractable>();
            properties = new MaterialPropertyBlock();
            normalScale = transform.localScale;

            Material material = meshRenderer.sharedMaterial;
            if (material != null)
            {
                if (material.HasProperty(BaseColorId))
                    colorProperty = BaseColorId;
                else if (material.HasProperty(ColorId))
                    colorProperty = ColorId;
            }
        }

        private void OnEnable()
        {
            interactable.selectEntered.AddListener(OnSelect);
        }

        private void OnDisable()
        {
            interactable.selectEntered.RemoveListener(OnSelect);
            pointerHovered = false;
            ApplyFeedback(0);
        }

        private void Update()
        {
            bool highlighted = pointerHovered || interactable.isHovered;
            bool selected = swarm != null && swarm.CurrentTarget == this;
            ApplyFeedback(highlighted ? 1 : selected ? 2 : 0);
        }

        private void ApplyFeedback(int feedback)
        {
            if (feedback == previousFeedback)
                return;

            previousFeedback = feedback;
            if (colorProperty == 0)
            {
                transform.localScale = normalScale * (feedback == 1 ? 1.09f : 1f);
                return;
            }

            if (feedback == 0)
            {
                meshRenderer.SetPropertyBlock(null);
                return;
            }

            properties.SetColor(colorProperty, feedback == 1 ? HoverColor : SelectedColor);
            meshRenderer.SetPropertyBlock(properties);
        }

        private void OnSelect(SelectEnterEventArgs args)
        {
            Select();
        }

        public void Select()
        {
            if (swarm != null && isActiveAndEnabled)
                swarm.ToggleTarget(this);
        }

        internal void SetPointerHovered(bool hovered)
        {
            pointerHovered = hovered;
        }

        internal Vector3 ToBoxSpace(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - box.center;
            Vector3 half = box.size * 0.5f;
            return new Vector3(local.x / half.x, local.y / half.y, local.z / half.z);
        }

        internal Vector3 FromBoxSpace(Vector3 boxPoint)
        {
            return transform.TransformPoint(box.center + Vector3.Scale(box.size * 0.5f, boxPoint));
        }

        internal Vector3 GetAttachmentSlot(int index, int count, float radius)
        {
            int face = index % 6;
            int axis = face / 2;
            int cell = index / 6;
            int cellsOnFace = (count + 5 - face) / 6;
            int columns = Mathf.CeilToInt(Mathf.Sqrt(cellsOnFace));
            int rows = Mathf.CeilToInt((float)cellsOnFace / columns);
            int row = cell / columns;
            int cellsInRow = Mathf.Min(columns, cellsOnFace - row * columns);

            Vector3 slot = Vector3.zero;
            slot[(axis + 1) % 3] = ((cell % columns + 0.5f) / cellsInRow * 2f - 1f) * 0.92f;
            slot[(axis + 2) % 3] = ((row + 0.5f) / rows * 2f - 1f) * 0.92f;

            Vector3 normal = Vector3.zero;
            normal[axis] = box.size[axis] * 0.5f;
            float halfWidth = transform.TransformVector(normal).magnitude;
            slot[axis] = (face % 2 == 0 ? 1f : -1f) * (1f + radius / halfWidth * 0.92f);
            return slot;
        }
    }
}
