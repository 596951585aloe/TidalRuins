using DiatomDemo.M01;
using UnityEngine;

namespace DiatomDemo
{
    [DisallowMultipleComponent]
    public sealed class DiatomSwarm : MonoBehaviour
    {
        [SerializeField] private Transform spherePrefab;
        [SerializeField, HideInInspector] private Camera pointerCamera;
        [SerializeField] private int swimSeed = 1827;
        [SerializeField, Min(1)] private int sphereCount = 65;
        [SerializeField] private Vector3 driftHalfExtent = new Vector3(1f, 0.52f, 0.22f);
        [SerializeField, Min(0.1f)] private float swimSeconds = 1.45f;

        private sealed class Agent
        {
            public Transform View;
            public Vector3 Home;
            public float Phase;
            public Vector3 Departure;
            public Vector3 Slot;
            public Vector3 ReleasePoint;
        }

        private Agent[] agents;
        private DiatomTarget target;
        private float attractionStarted;
        private float releasedAt = float.NegativeInfinity;
        private float sphereRadius;

        private FlockMotion flock;
        private Vector3[] flockPositions;
        private bool flockInitialized;

        public DiatomTarget CurrentTarget => target;
        public int AttachedCount { get; private set; }
        public int AgentCount => agents?.Length ?? 0;

        private void Awake()
        {
            if (spherePrefab == null)
            {
                enabled = false;
                return;
            }

            flock = GetComponent<FlockMotion>();
            if (flock != null)
                flockPositions = new Vector3[sphereCount];

#if UNITY_EDITOR
            // Keep the pointer on scene copies made before the input component was split out.
            if (pointerCamera != null && !TryGetComponent<DiatomDesktopInput>(out _))
                gameObject.AddComponent<DiatomDesktopInput>().SetCamera(pointerCamera);
#endif

            var random = new System.Random(swimSeed);
            agents = new Agent[sphereCount];

            for (int i = 0; i < agents.Length; i++)
            {
                var home = new Vector3(
                    (float)(random.NextDouble() * 2d - 1d) * driftHalfExtent.x,
                    (float)(random.NextDouble() * 2d - 1d) * driftHalfExtent.y,
                    (float)(random.NextDouble() * 2d - 1d) * driftHalfExtent.z);
                Transform sphere = Instantiate(spherePrefab, transform);
                sphere.name = $"Diatom {i + 1:00}";
                sphere.localPosition = home;
                agents[i] = new Agent
                {
                    View = sphere,
                    Home = home,
                    Phase = (float)random.NextDouble() * Mathf.PI * 2f,
                };
            }

            sphereRadius = Mathf.Abs(agents[0].View.lossyScale.x) * 0.5f;
        }

        private void Update()
        {
            if (target != null && !target.isActiveAndEnabled)
                Release();

            float time = Time.time;
            if (target == null)
                UpdateDrift(time);
            else
                UpdateAttraction(time - attractionStarted);
        }

        public void ToggleTarget(DiatomTarget next)
        {
            if (!isActiveAndEnabled || next == null)
                return;

            if (target == next)
            {
                Release();
                return;
            }

            target = next;
            flockInitialized = false;
            attractionStarted = Time.time;
            AttachedCount = 0;

            for (int i = 0; i < agents.Length; i++)
            {
                Agent agent = agents[i];
                agent.Departure = target.ToBoxSpace(agent.View.position);
                agent.Slot = target.GetAttachmentSlot(i, agents.Length, sphereRadius);
            }
        }

        public void Release()
        {
            if (target == null)
                return;

            Vector3 center = target.FromBoxSpace(Vector3.zero);
            foreach (Agent agent in agents)
            {
                Vector3 position = agent.View.position;
                Vector3 outward = (position - center).normalized;
                agent.ReleasePoint = position + outward * 0.25f;
            }

            target = null;
            releasedAt = Time.time;
            AttachedCount = 0;
        }

        private void UpdateAttraction(float elapsed)
        {
            AttachedCount = 0;
            foreach (Agent agent in agents)
            {
                float wave = (Mathf.Sin(agent.Phase) + 1f) * 0.5f;
                float progress = Mathf.Clamp01((elapsed - wave * 0.30f) / (swimSeconds + wave * 0.32f));
                if (progress >= 1f)
                {
                    agent.View.position = target.FromBoxSpace(agent.Slot);
                    AttachedCount++;
                    continue;
                }

                float eased = Mathf.SmoothStep(0f, 1f, progress);
                Vector3 point = Vector3.Slerp(agent.Departure, agent.Slot, eased);
                float curve = Mathf.Sin(progress * Mathf.PI);
                point += new Vector3(Mathf.Cos(agent.Phase), Mathf.Sin(agent.Phase), 0f) * (curve * 0.42f);

                // A path across two faces can cut the corner of the cube. Keep the sphere outside.
                float outerAxis = Mathf.Max(Mathf.Abs(point.x), Mathf.Max(Mathf.Abs(point.y), Mathf.Abs(point.z)));
                float clearance = 1f + 0.12f * curve;
                if (outerAxis > 0.0001f && outerAxis < clearance)
                    point *= clearance / outerAxis;

                agent.View.position = target.FromBoxSpace(point);
            }
        }

        private void UpdateDrift(float time)
        {
            bool scattering = time - releasedAt < 0.36f;
            if (!scattering && flock != null && flock.isActiveAndEnabled)
            {
                UpdateFlock();
                return;
            }

            foreach (Agent agent in agents)
            {
                Vector3 offset = new Vector3(
                    Mathf.Sin(time * 0.92f + agent.Phase) * 0.14f,
                    Mathf.Sin(time * 1.24f + agent.Phase) * 0.095f,
                    Mathf.Cos(time * 0.78f + agent.Phase) * 0.10f);
                Vector3 destination = scattering
                    ? agent.ReleasePoint
                    : transform.TransformPoint(agent.Home + offset);

                agent.View.position = Vector3.MoveTowards(
                    agent.View.position, destination, (scattering ? 0.78f : 0.56f) * Time.deltaTime);
            }
        }

        private void UpdateFlock()
        {
            if (!flockInitialized)
            {
                for (int i = 0; i < agents.Length; i++)
                    flockPositions[i] = agents[i].View.position;
                flock.ResetMotion(flockPositions, agents.Length, swimSeed);
                flockInitialized = true;
            }

            flock.Advance(Time.deltaTime);
            for (int i = 0; i < agents.Length; i++)
                agents[i].View.position = flock.RenderPosition(i);
        }
    }
}
