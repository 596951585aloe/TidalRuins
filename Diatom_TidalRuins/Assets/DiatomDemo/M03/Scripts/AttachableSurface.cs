using System.Collections.Generic;
using UnityEngine;

namespace DiatomDemo.M03
{
    public readonly struct SurfaceContact
    {
        public readonly Vector3 LocalPosition;
        public readonly Vector3 LocalNormal;
        public readonly float Distance;

        public SurfaceContact(Vector3 position, Vector3 normal, float distance)
        {
            LocalPosition = position;
            LocalNormal = normal;
            Distance = distance;
        }
    }

    internal readonly struct SurfaceReservation
    {
        public readonly int Id;
        public readonly int Revision;
        public readonly SurfaceContact Contact;

        public readonly SpeciesId Species;

        public SurfaceReservation(int id, int revision, SurfaceContact contact, SpeciesId species)
        {
            Id = id;
            Revision = revision;
            Contact = contact;
            Species = species;
        }
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Diatom/M03/Attachable Surface")]
    public sealed class AttachableSurface : MonoBehaviour
    {
        [Tooltip("A Box, Sphere or Mesh Collider on this object or a child.")]
        [SerializeField] private Collider surfaceCollider;
        [SerializeField] private bool allowAttachment = true;
        [SerializeField] private SpeciesMask allowedSpecies = SpeciesMask.All;
        [SerializeField, Min(0.005f)] private float detectionDistance = 0.13f;
        [SerializeField, Range(0f, 1f)] private float probability = 0.52f;
        [SerializeField, Min(0)] private int capacity = 14;
        [SerializeField, Min(0f)] private float minimumSpacing = 0.10f;
        [SerializeField, Min(0f)] private float attachmentStrength = 1f;
        [SerializeField, Min(0f)] private float surfaceOffset = 0.028f;
        [SerializeField, Min(0f)] private float detachmentThreshold = 1.25f;
        [SerializeField] private bool showDebug = true;

        internal static readonly List<AttachableSurface> Active = new(16);
        private readonly List<SurfaceReservation> occupied = new(32);
        private int revision;
        private int nextId;
        private int boundsFrame = -1;
        private Bounds cachedBounds;

        public Collider SurfaceCollider => surfaceCollider;
        public int OccupiedCount => occupied.Count;
        public int Capacity => capacity;
        public float DetectionDistance => detectionDistance;
        public float Probability => probability;
        public float Offset => surfaceOffset;
        public float BreakForce => detachmentThreshold * attachmentStrength;
        public bool ShowDebug => showDebug;
        public bool ColliderAvailable => surfaceCollider != null && surfaceCollider.enabled && surfaceCollider.gameObject.activeInHierarchy
            && (surfaceCollider is BoxCollider || surfaceCollider is SphereCollider || surfaceCollider is MeshCollider);

        internal Bounds? CaptureRegion { get; set; }
        internal float CaptureCeiling { get; set; } = float.PositiveInfinity;
        static readonly Vector3[] ProbeDirections = {
            Vector3.down, Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back
        };
        public bool AllowsAttachment => allowAttachment && allowedSpecies != SpeciesMask.None && ColliderAvailable && isActiveAndEnabled;

        public int CountOccupied(SpeciesId species)
        {
            int count = 0;
            foreach (SurfaceReservation reservation in occupied)
            {
                if (reservation.Species == species && IsReserved(reservation))
                    count++;
            }
            return count;
        }

        private void Reset()
        {
            surfaceCollider = GetComponent<BoxCollider>();
            if (surfaceCollider == null)
                surfaceCollider = GetComponent<SphereCollider>();
        }

        private void OnEnable()
        {
            if (surfaceCollider == null)
                Reset();
            boundsFrame = -1;
            Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
            occupied.Clear();
            revision++;
        }

        internal void ConfigureCapture(int count, float range, float spacing, float offset)
        {
            capacity = count;
            detectionDistance = range;
            minimumSpacing = spacing;
            surfaceOffset = offset;
        }

        public void SetAttachmentAllowed(bool value) => allowAttachment = value;
        public void SetDebugVisible(bool value) => showDebug = value;

        public bool TrySample(Vector3 position, out SurfaceContact contact)
        {
            contact = default;
            if (!ColliderAvailable)
                return false;

            Transform frame = surfaceCollider.transform;
            if (surfaceCollider is BoxCollider box)
            {
                Vector3 local = frame.InverseTransformPoint(position) - box.center;
                Vector3 half = box.size * 0.5f;
                Vector3 point = new(Mathf.Clamp(local.x, -half.x, half.x),
                    Mathf.Clamp(local.y, -half.y, half.y), Mathf.Clamp(local.z, -half.z, half.z));

                Vector3 delta = local - point;
                int axis = 0;
                if (delta.sqrMagnitude > 0.00000001f)
                {
                    if (Mathf.Abs(delta.y) > Mathf.Abs(delta.x)) axis = 1;
                    if (Mathf.Abs(delta.z) > Mathf.Abs(delta[axis])) axis = 2;
                }
                else
                {
                    Vector3 scale = AbsoluteScale(frame);
                    Vector3 distances = Vector3.Scale(half - new Vector3(Mathf.Abs(local.x),
                        Mathf.Abs(local.y), Mathf.Abs(local.z)), scale);
                    if (distances.y < distances.x) axis = 1;
                    if (distances.z < distances[axis]) axis = 2;
                    point[axis] = local[axis] < 0f ? -half[axis] : half[axis];
                }

                Vector3 normal = Vector3.zero;
                normal[axis] = local[axis] < 0f ? -1f : 1f;
                point += box.center;
                contact = new SurfaceContact(point, normal, Vector3.Distance(position, frame.TransformPoint(point)));
                return true;
            }

            if (surfaceCollider is MeshCollider mesh)
            {
                // Non-convex meshes do not support ClosestPoint. Probe the actual triangles.
                float best = detectionDistance;
                bool found = false;
                foreach (var direction in ProbeDirections)
                {
                    if (!mesh.Raycast(new Ray(position, direction), out var hit, best) ||
                        hit.point.y > CaptureCeiling || (CaptureRegion is Bounds zone && !zone.Contains(hit.point))) continue;
                    best = hit.distance;
                    contact = new SurfaceContact(frame.InverseTransformPoint(hit.point),
                        frame.localToWorldMatrix.transpose.MultiplyVector(hit.normal).normalized, best);
                    found = true;
                }
                return found;
            }

            var sphere = (SphereCollider)surfaceCollider;
            Vector3 center = frame.TransformPoint(sphere.center);
            Vector3 offset = position - center;
            float distance = offset.magnitude;
            float radius = WorldSphereRadius(sphere);
            Vector3 worldNormal = distance > 0.00001f ? offset / distance : frame.up;
            Vector3 worldPoint = center + worldNormal * radius;
            Vector3 localNormal = frame.localToWorldMatrix.transpose.MultiplyVector(worldNormal).normalized;
            contact = new SurfaceContact(frame.InverseTransformPoint(worldPoint), localNormal, Mathf.Abs(distance - radius));
            return true;
        }

        internal bool TryNearby(Vector3 position, float maxDistance, SpeciesId species, out SurfaceContact contact)
        {
            contact = default;
            if (!AllowsAttachment || !allowedSpecies.Includes(species) || occupied.Count >= capacity || probability <= 0f)
                return false;

            float range = Mathf.Min(maxDistance, detectionDistance);
            if (boundsFrame != Time.frameCount)
            {
                cachedBounds = surfaceCollider.bounds;
                boundsFrame = Time.frameCount;
            }

            return cachedBounds.SqrDistance(position) <= range * range
                && TrySample(position, out contact) && contact.Distance <= range && HasSpace(contact);
        }

        internal bool HasSpace(SurfaceContact contact)
        {
            if (!AllowsAttachment || occupied.Count >= capacity)
                return false;
            if (minimumSpacing <= 0f)
                return true;

            Transform frame = surfaceCollider.transform;
            Vector3 point = frame.TransformPoint(contact.LocalPosition);
            float min = minimumSpacing * minimumSpacing;
            foreach (SurfaceReservation reservation in occupied)
            {
                if ((frame.TransformPoint(reservation.Contact.LocalPosition) - point).sqrMagnitude < min)
                    return false;
            }
            return true;
        }

        internal bool TryReserve(SurfaceContact contact, SpeciesId species, out SurfaceReservation reservation)
        {
            reservation = default;
            if (!allowedSpecies.Includes(species) || !HasSpace(contact))
                return false;

            reservation = new SurfaceReservation(++nextId, revision, contact, species);
            occupied.Add(reservation);
            return true;
        }

        internal bool IsReserved(SurfaceReservation reservation)
        {
            if (!AllowsAttachment || !allowedSpecies.Includes(reservation.Species) || reservation.Revision != revision || capacity == 0)
                return false;
            if (occupied.Count <= capacity)
                return true;
            for (int i = 0; i < capacity; i++)
            {
                if (occupied[i].Id == reservation.Id)
                    return true;
            }
            return false;
        }

        internal void Release(SurfaceReservation reservation)
        {
            if (reservation.Revision != revision)
                return;
            for (int i = 0; i < occupied.Count; i++)
            {
                if (occupied[i].Id != reservation.Id)
                    continue;

                occupied.RemoveAt(i);
                return;
            }
        }

        internal SurfaceContact OccupiedPoint(int index) => occupied[index].Contact;

        public void WorldPose(SurfaceContact contact, out Vector3 point, out Vector3 normal, out Vector3 tangent)
        {
            Transform frame = surfaceCollider.transform;
            normal = frame.worldToLocalMatrix.transpose.MultiplyVector(contact.LocalNormal).normalized;
            point = frame.TransformPoint(contact.LocalPosition);
            tangent = Vector3.ProjectOnPlane(frame.forward, normal);
            if (tangent.sqrMagnitude < 0.001f)
                tangent = Vector3.ProjectOnPlane(frame.right, normal);
            tangent.Normalize();
        }

        internal SurfaceContact DebugSample(int index, int total)
        {
            Transform frame = surfaceCollider.transform;
            if (surfaceCollider is SphereCollider sphere)
            {
                float y = 1f - 2f * (index + 0.5f) / total;
                float angle = index * 2.399963f;
                float rim = Mathf.Sqrt(1f - y * y);
                Vector3 ray = frame.TransformDirection(new Vector3(Mathf.Cos(angle) * rim, y, Mathf.Sin(angle) * rim));
                TrySample(frame.TransformPoint(sphere.center) + ray * WorldSphereRadius(sphere), out SurfaceContact hit);
                return hit;
            }

            if (surfaceCollider is MeshCollider) return default;
            var box = (BoxCollider)surfaceCollider;
            int axis = index % 6 / 2;
            int faceCount = (total + 5 - index % 6) / 6;
            int side = Mathf.CeilToInt(Mathf.Sqrt(faceCount));
            int cell = index / 6;
            Vector3 point = Vector3.zero;
            point[axis] = index % 2 == 0 ? 1f : -1f;
            point[(axis + 1) % 3] = ((cell % side + 0.5f) / side * 2f - 1f) * 0.9f;
            point[(axis + 2) % 3] = ((cell / side + 0.5f) / side * 2f - 1f) * 0.9f;
            Vector3 normal = Vector3.zero;
            normal[axis] = point[axis];
            return new SurfaceContact(box.center + Vector3.Scale(box.size * 0.5f, point), normal, 0f);
        }

        internal static Vector3 AbsoluteScale(Transform frame)
        {
            Vector3 value = frame.lossyScale;
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        internal static float WorldSphereRadius(SphereCollider sphere)
        {
            Vector3 scale = AbsoluteScale(sphere.transform);
            return sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
        }
    }
}
