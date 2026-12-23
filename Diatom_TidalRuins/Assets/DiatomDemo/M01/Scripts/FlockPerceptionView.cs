using UnityEngine;

namespace DiatomDemo.M01
{
    [DisallowMultipleComponent]
    public sealed class FlockPerceptionView : MonoBehaviour
    {
        [SerializeField] private FlockMotion motion;
        [SerializeField] private LineRenderer[] rings;
        [SerializeField, Min(0)] private int agentIndex;
        [SerializeField] private FlockRule rule = FlockRule.Separation;
        [SerializeField] private bool showRange;
        [SerializeField, Range(12, 64)] private int segments = 32;
        [SerializeField, Min(0.001f)] private float lineWidth = 0.006f;

        public FlockRule Rule => rule;
        public bool Showing => showRange;

        private void Awake()
        {
            int steps = Mathf.Max(12, segments);
            for (int plane = 0; plane < rings.Length; plane++)
            {
                LineRenderer ring = rings[plane];
                ring.positionCount = steps;
                ring.widthMultiplier = lineWidth;
                for (int i = 0; i < steps; i++)
                {
                    float angle = (float)i / steps * Mathf.PI * 2f;
                    float sin = Mathf.Sin(angle);
                    float cos = Mathf.Cos(angle);
                    ring.SetPosition(i, plane switch
                    {
                        0 => new Vector3(cos, sin, 0f),
                        1 => new Vector3(cos, 0f, sin),
                        _ => new Vector3(0f, cos, sin)
                    });
                }
            }
        }

        public void SetVisible(bool visible)
        {
            showRange = visible;
        }

        public void SetRule(FlockRule value)
        {
            rule = value;
        }

        private void LateUpdate()
        {
            bool visible = showRange && motion != null && motion.Count > 0 && motion.CurrentProfile != null;
            if (visible)
            {
                transform.position = motion.RenderPosition(Mathf.Clamp(agentIndex, 0, motion.Count - 1));
                float radius = motion.CurrentProfile.GetRule(rule).radius;
                transform.localScale = Vector3.one * radius;
            }

            foreach (LineRenderer ring in rings)
                ring.enabled = visible;
        }

        private void OnDisable()
        {
            foreach (LineRenderer ring in rings)
                ring.enabled = false;
        }
    }
}
