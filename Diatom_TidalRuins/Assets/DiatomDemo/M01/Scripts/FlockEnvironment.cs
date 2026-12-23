using UnityEngine;

namespace DiatomDemo.M01
{
    [AddComponentMenu("Diatom/M01/Flock Environment")]
    [DisallowMultipleComponent]
    public sealed class FlockEnvironment : MonoBehaviour
    {
        [SerializeField] private Vector3 halfExtents = new(1.15f, 0.65f, 0.72f);
        [SerializeField] private LayerMask obstacleLayers = Physics.DefaultRaycastLayers;
        [SerializeField, Min(0.001f)] private float agentRadius = 0.033f;
        [SerializeField, Min(0.001f)] private float contactSkin = 0.005f;
        [SerializeField] private Color boundsColor = new(0.15f, 0.83f, 0.78f, 0.8f);

        public Vector3 HalfExtents => halfExtents;

        internal void SetVolume(Vector3 extents, float radius)
        {
            halfExtents = Vector3.Max(extents, Vector3.one * .1f);
            agentRadius = Mathf.Max(.005f, radius);
        }

        internal Vector3 SpawnPoint(System.Random random, Transform spawnCenter = null, Vector3 spawnHalfExtents = default)
        {
            Transform frame = spawnCenter != null ? spawnCenter : transform;
            Vector3 extent = spawnCenter != null ? spawnHalfExtents : halfExtents;
            Vector3 point = frame.position;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vector3 local = new(
                    (float)(random.NextDouble() * 2d - 1d) * extent.x,
                    (float)(random.NextDouble() * 2d - 1d) * extent.y,
                    (float)(random.NextDouble() * 2d - 1d) * extent.z);
                point = frame.TransformPoint(local * 0.78f);
                if (!Physics.CheckSphere(point, agentRadius + contactSkin, obstacleLayers,
                    QueryTriggerInteraction.Ignore))
                    break;
            }
            return point;
        }

        internal Vector3 BoundarySteering(Vector3 position, float radius)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            Vector3 force = Vector3.zero;
            // Compute the distance along each of the volume's local axes.
            for (int axis = 0; axis < 3; axis++)
            {
                float towardPositiveWall = 1f - Mathf.Clamp01((halfExtents[axis] - local[axis]) / radius);
                float towardNegativeWall = 1f - Mathf.Clamp01((halfExtents[axis] + local[axis]) / radius);
                force[axis] = towardNegativeWall * towardNegativeWall - towardPositiveWall * towardPositiveWall;
            }
            return transform.TransformDirection(force);
        }

        internal void Contain(ref Vector3 position, ref Vector3 velocity)
        {
            Vector3 point = transform.InverseTransformPoint(position);
            Vector3 direction = transform.InverseTransformDirection(velocity);
            bool touched = false;
            for (int axis = 0; axis < 3; axis++)
            {
                float edge = Mathf.Max(0.01f, halfExtents[axis] - agentRadius);
                if (Mathf.Abs(point[axis]) <= edge)
                    continue;

                touched = true;
                float sign = Mathf.Sign(point[axis]);
                point[axis] = sign * edge;
                if (direction[axis] * sign > 0f)
                    direction[axis] *= -0.30f;
            }

            if (touched)
            {
                position = transform.TransformPoint(point);
                velocity = transform.TransformDirection(direction);
            }
        }

        internal Vector3 ObstacleSteering(Vector3 position, Vector3 heading, float radius, int turnSide)
        {
            if (!Cast(position, heading, radius, out RaycastHit hit))
                return Vector3.zero;

            float urgency = 1f - Mathf.Clamp01(hit.distance / radius);
            return (SurfaceTangent(heading, hit.normal, turnSide) + hit.normal * 0.55f)
                * (0.22f + urgency * 0.78f);
        }

        internal Vector3 AdvancePastObstacles(Vector3 position, ref Vector3 velocity, float step, int turnSide)
        {
            float speed = velocity.magnitude;
            if (speed < 0.0001f)
                return position;

            Vector3 heading = velocity / speed;
            float distance = speed * step;
            if (!Cast(position, heading, distance + contactSkin, out RaycastHit hit))
                return position + velocity * step;

            velocity = SurfaceTangent(heading, hit.normal, turnSide) * (speed * 0.65f);
            return position + heading * Mathf.Max(0f, hit.distance - contactSkin);
        }

        private bool Cast(Vector3 position, Vector3 direction, float distance, out RaycastHit hit)
        {
            return Physics.SphereCast(position, agentRadius, direction, out hit, distance, obstacleLayers,
                QueryTriggerInteraction.Ignore);
        }

        private static Vector3 SurfaceTangent(Vector3 heading, Vector3 normal, int turnSide)
        {
            Vector3 tangent = Vector3.ProjectOnPlane(heading, normal);
            if (tangent.sqrMagnitude > 0.01f)
                return tangent.normalized;

            Vector3 axis = Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right;
            return Vector3.Cross(normal, axis).normalized * turnSide;
        }

        private void OnValidate()
        {
            halfExtents = Vector3.Max(halfExtents, Vector3.one * 0.05f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = boundsColor;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, halfExtents * 2f);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
