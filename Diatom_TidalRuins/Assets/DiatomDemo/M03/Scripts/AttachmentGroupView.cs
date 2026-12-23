using UnityEngine;

namespace DiatomDemo.M03
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Diatom/M03/Attachment Group View")]
    public sealed class AttachmentGroupView : MonoBehaviour, M01.IFlockGroupPresentation
    {
        [SerializeField] private SurfaceAttachment attachment;
        [SerializeField] private Color freeColor = new(0.25f, 0.91f, 0.89f);
        [SerializeField] private Color attachedColor = new(1f, 0.73f, 0.29f);
        [SerializeField] private Color detachedColor = new(1f, 0.30f, 0.38f);
        [SerializeField, Min(0.1f)] private float turnSharpness = 12f;
        [SerializeField, Min(0f)] private float swayDegrees = 11f;
        [SerializeField, Min(0f)] private float swaySpeed = 2.5f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");
        private MaterialPropertyBlock properties;
        private Renderer[] renderers;
        private AttachmentState[] previous;

        private void Awake() => properties = new MaterialPropertyBlock();

        public void Bind(Transform[] agents, int count)
        {
            if (renderers == null || renderers.Length < count)
            {
                renderers = new Renderer[count];
                previous = new AttachmentState[count];
            }

            for (int i = 0; i < count; i++)
            {
                renderers[i] = agents[i].GetComponentInChildren<Renderer>(true);
                previous[i] = (AttachmentState)(-1);
            }
        }

        public void Present(int index, Transform agent, float dt)
        {
            if (attachment == null || renderers == null)
                return;

            AttachmentState state = attachment.StateAt(index);
            if (previous[index] != state)
            {
                previous[index] = state;
                Renderer renderer = renderers[index];
                if (renderer != null)
                {
                    Color color = state switch
                    {
                        AttachmentState.Attached => attachedColor,
                        AttachmentState.Detached => detachedColor,
                        _ => freeColor
                    };
                    renderer.GetPropertyBlock(properties);
                    properties.SetColor(BaseColor, color);
                    properties.SetColor(LegacyColor, color);
                    renderer.SetPropertyBlock(properties);
                }
            }

            if (state != AttachmentState.Attached || !attachment.TryGetPose(index, out _, out Vector3 normal, out Vector3 tangent))
                return;

            float twist = Mathf.Sin(Time.time * swaySpeed + index * 1.63f) * swayDegrees;
            Quaternion pose = Quaternion.AngleAxis(twist, normal) * Quaternion.LookRotation(tangent, normal);
            agent.rotation = Quaternion.Slerp(agent.rotation, pose, 1f - Mathf.Exp(-turnSharpness * dt));
        }
    }
}
