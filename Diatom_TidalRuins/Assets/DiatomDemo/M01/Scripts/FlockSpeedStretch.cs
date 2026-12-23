using UnityEngine;

namespace DiatomDemo.M01
{
    // One set of settings per group. Each agent keeps its own smoothed pose in its Transform.
    [System.Serializable]
    public sealed class FlockSpeedStretch
    {
        public enum Mode { NamedSpecies, All, Off }

        [Tooltip("Named Species affects Drifter, Sinker and Tolerant. A custom presentation takes priority.")]
        [SerializeField] private Mode mode = Mode.NamedSpecies;
        [SerializeField, Range(1f, 2.5f)] private float maxStretch = 1.65f;
        [SerializeField, Range(0.02f, 0.5f)] private float responseSeconds = 0.12f;

        private Vector3 originalScale, roundScale;
        private Quaternion originalRotation;
        private float blend;
        private bool active;

        private bool ShouldApply(SpeciesId species, bool ownsPose) =>
            ownsPose && (mode == Mode.All || (mode == Mode.NamedSpecies && species != SpeciesId.Unspecified));

        internal void Reset(Transform[] agents, int count, Transform prefab, SpeciesId species, bool ownsPose)
        {
            originalScale = prefab.localScale;
            originalRotation = prefab.localRotation;
            roundScale = ownsPose ? RoundBodyScale(prefab) : originalScale;
            active = ShouldApply(species, ownsPose);
            if (ownsPose)
                ResetPose(agents, count, active ? roundScale : originalScale);
        }

        internal bool BeginFrame(Transform[] agents, int count, SpeciesId species, bool ownsPose, float dt)
        {
            bool enabled = ShouldApply(species, ownsPose);
            if (active && !enabled)
                ResetPose(agents, count, originalScale);
            active = enabled;
            if (active)
                blend = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, responseSeconds));
            return active;
        }

        internal void Apply(Transform agent, Vector3 velocity, FlockProfile profile)
        {
            float speed = velocity.magnitude;
            float t = Mathf.InverseLerp(profile.minimumSpeed, profile.maximumSpeed, speed);
            float target = Mathf.Lerp(1f, maxStretch, t);
            float length = Mathf.Lerp(agent.localScale.z / roundScale.z, target, blend);
            float width = 1f / Mathf.Sqrt(length);
            agent.localScale = new Vector3(roundScale.x * width, roundScale.y * width, roundScale.z * length);

            if (speed < 0.001f)
                return;

            // Both ends are equivalent. Avoid a 180-degree flip on direction reversal.
            Vector3 axis = agent.forward;
            Vector3 direction = velocity / speed;
            if (Vector3.Dot(axis, direction) < 0f)
                direction = -direction;
            agent.rotation = Quaternion.FromToRotation(axis, Vector3.Lerp(axis, direction, blend)) * agent.rotation;
        }

        private void ResetPose(Transform[] agents, int count, Vector3 scale)
        {
            for (int i = 0; i < count; i++)
            {
                agents[i].localScale = scale;
                agents[i].localRotation = originalRotation;
            }
        }

        // L01 bodies are axis-aligned ellipsoids with smaller decorative meshes.
        // Measure the largest aligned mesh once, so stripes and rings scale with the body.
        private static Vector3 RoundBodyScale(Transform prefab)
        {
            Vector3 scale = prefab.localScale;
            Vector3 result = scale;
            float largest = 0f;
            foreach (MeshFilter part in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                Transform child = part.transform;
                if (child.parent != prefab || child.localRotation != Quaternion.identity || !part.sharedMesh)
                    continue;
                Vector3 size = Vector3.Scale(child.localScale, part.sharedMesh.bounds.size);
                float volume = size.x * size.y * size.z;
                if (volume <= largest || size.x <= 0f || size.y <= 0f || size.z <= 0f)
                    continue;
                largest = volume;
                float diameter = Mathf.Pow(volume, 1f / 3f);
                result = new Vector3(scale.x * diameter / size.x, scale.y * diameter / size.y, scale.z * diameter / size.z);
            }
            return result;
        }
    }
}
