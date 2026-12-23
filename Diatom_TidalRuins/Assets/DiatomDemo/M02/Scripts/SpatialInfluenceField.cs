using System.Collections.Generic;
using UnityEngine;

namespace DiatomDemo.M02
{
    public enum FieldKind { Attraction, Repulsion, Current, Vortex }

    public readonly struct FieldSample
    {
        public readonly Vector3 Vector;
        public readonly float Strength;

        public FieldSample(Vector3 vector, float strength)
        {
            Vector = vector;
            Strength = strength;
        }
    }

    [AddComponentMenu("Diatom/M02/Spatial Influence Field")]
    [DisallowMultipleComponent]
    public sealed class SpatialInfluenceField : MonoBehaviour
    {
        [SerializeField] private FieldKind kind;
        [SerializeField] private bool fieldEnabled = true;
        [SerializeField, Min(0.01f)] private float radius = 0.65f;
        [SerializeField, Min(0f)] private float intensity = 1.45f;
        [Tooltip("Local flow direction or vortex axis. Radial fields use the direction to or from their centre.")]
        [SerializeField] private Vector3 localDirection = Vector3.up;
        [Tooltip("1 is linear. Higher values concentrate the influence toward the centre.")]
        [SerializeField, Min(0.05f)] private float falloff = 1.15f;
        [SerializeField] private Color color = Color.cyan;
        [SerializeField] private SpeciesMask affectedSpecies = SpeciesMask.All;

        private static readonly List<SpatialInfluenceField> Active = new(8);

        public FieldKind Kind => kind;
        public float Radius => Mathf.Max(0.01f, radius);
        public bool FieldEnabled => fieldEnabled;
        public Color Color => color;
        public Vector3 Axis => transform.TransformDirection(
            localDirection.sqrMagnitude > 0.0001f ? localDirection.normalized : Vector3.up);

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        public void Toggle() => SetFieldEnabled(!fieldEnabled);
        public void SetFieldEnabled(bool value) => fieldEnabled = value;

        public bool Affects(SpeciesId species) => affectedSpecies.Includes(species);

        public FieldSample Sample(Vector3 position) => SampleFrom(position, transform.position);

        internal FieldSample SampleFrom(Vector3 position, Vector3 origin)
        {
            if (!isActiveAndEnabled || !fieldEnabled || intensity <= 0f)
                return default;

            Vector3 offset = position - origin;
            float range = Radius;
            float squared = offset.sqrMagnitude;
            if (squared >= range * range)
                return default;

            float taper = Mathf.Pow(1f - Mathf.Sqrt(squared) / range, Mathf.Max(0.05f, falloff));
            Vector3 direction;
            switch (kind)
            {
                case FieldKind.Current: direction = Axis; break;
                case FieldKind.Vortex: direction = SoftDirection(Vector3.Cross(Axis, offset), range); break;
                case FieldKind.Attraction: direction = -SoftDirection(offset, range); break;
                default: direction = SoftDirection(offset, range); break;
            }

            Vector3 vector = direction * (intensity * taper);
            return new FieldSample(vector, vector.magnitude);
        }

        public static FieldSample SampleAll(Vector3 position, SpeciesId? species = null, float attractionResponse = 1f)
        {
            Vector3 vector = Vector3.zero;
            float strength = 0f;
            foreach (SpatialInfluenceField field in Active)
            {
                if (species.HasValue && !field.Affects(species.Value))
                    continue;

                FieldSample current = field.Sample(position);
                float response = field.kind == FieldKind.Attraction ? attractionResponse : 1f;
                vector += current.Vector * response;
                strength += current.Strength * response;
            }
            return new FieldSample(vector, strength);
        }

        private static Vector3 SoftDirection(Vector3 value, float range)
        {
            return value / Mathf.Max(value.magnitude, range * 0.09f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = fieldEnabled ? color : UnityEngine.Color.gray;
            Gizmos.DrawWireSphere(transform.position, Radius);
        }
    }
}
