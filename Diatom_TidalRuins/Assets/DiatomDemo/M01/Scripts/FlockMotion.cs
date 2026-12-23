using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace DiatomDemo.M01
{
    [AddComponentMenu("Diatom/M01/Flock Motion")]
    [DisallowMultipleComponent]
    public sealed class FlockMotion : MonoBehaviour
    {
        [SerializeField] private FlockProfile profile;
        [SerializeField] private FlockEnvironment environment;
        [Tooltip("Optional component implementing IFlockSteeringSource. It affects autonomous movement.")]
        [SerializeField] private MonoBehaviour steeringSource;
        [Tooltip("Optional component implementing IFlockPoseConstraint. The flock remains the position writer.")]
        [SerializeField] private MonoBehaviour poseConstraint;
        [SerializeField, Range(10, 90)] private int ticksPerSecond = 30;
        [SerializeField, Range(1, 6)] private int maximumStepsPerFrame = 3;

        [Tooltip("Live copy of the profile. Edit this while in Play Mode.")]
        [SerializeField] private FlockProfile runtimeProfile;

        private struct Body
        {
            public Vector3 position;
            public Vector3 velocity;
            public float phase;
            public bool pinned;
        }

        private static readonly ProfilerMarker StepMarker = new("Diatom.M01.FlockStep");
        private readonly Dictionary<Vector3Int, int> cellHeads = new(256);
        private int[] nextInCell;
        private Body[] current;
        private Body[] next;
        private float remainder;
        private float simulationTime;
        private float cellSize;

        public int Count { get; private set; }
        public FlockEnvironment Environment => environment;
        public FlockProfile BaseProfile => profile;
        private IFlockPoseConstraint ActiveConstraint => poseConstraint != null && poseConstraint.isActiveAndEnabled
            ? poseConstraint as IFlockPoseConstraint : null;
        public FlockProfile CurrentProfile => runtimeProfile != null ? runtimeProfile : profile;

        public FlockProfile EditableProfile
        {
            get
            {
                if (runtimeProfile == null)
                {
                    runtimeProfile = profile != null ? Instantiate(profile) : ScriptableObject.CreateInstance<FlockProfile>();
                    runtimeProfile.name = "Flock Profile (Live)";
                    runtimeProfile.hideFlags = HideFlags.DontSave;
                }
                return runtimeProfile;
            }
        }

        internal void Configure(FlockProfile settings, FlockEnvironment volume, MonoBehaviour steering, MonoBehaviour constraint)
        {
            profile = settings;
            environment = volume;
            steeringSource = steering;
            poseConstraint = constraint;
        }

        public void ResetMotion(Vector3[] positions, int count, int seed)
        {
            Count = count;
            ActiveConstraint?.ResetAgents(count, seed);
            if (current == null || current.Length < count)
            {
                current = new Body[count];
                next = new Body[count];
                nextInCell = new int[count];
            }

            var random = new System.Random(seed);
            float speed = EditableProfile.cruiseSpeed;
            for (int i = 0; i < count; i++)
            {
                float heading = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector3 direction = new(Mathf.Cos(heading), (float)random.NextDouble() * 0.5f - 0.25f, Mathf.Sin(heading));
                current[i] = new Body
                {
                    position = positions[i],
                    velocity = direction.normalized * speed,
                    phase = (float)random.NextDouble() * Mathf.PI * 2f,
                };
                next[i] = current[i];
            }
            simulationTime = 0f;
            remainder = 0f;
        }

        public void Advance(float deltaTime)
        {
            if (Count == 0)
                return;

            float dt = 1f / Mathf.Max(1, ticksPerSecond);
            int limit = Mathf.Max(1, maximumStepsPerFrame);
            remainder += Mathf.Min(deltaTime, dt * limit);
            for (int i = 0; i < limit && remainder >= dt; i++)
            {
                Step(dt);
                remainder -= dt;
            }
        }

        public Vector3 VelocityAt(int index) => current[index].pinned ? Vector3.zero : current[index].velocity;

        public Vector3 RenderPosition(int index)
        {
            if (ActiveConstraint is { } constraint && constraint.TryGetAnchor(index, out Vector3 anchor))
                return anchor;

            float alpha = Mathf.Clamp01(remainder * ticksPerSecond);
            return Vector3.Lerp(next[index].position, current[index].position, alpha);
        }

        private void Step(float dt)
        {
            using var measurement = StepMarker.Auto();
            FlockProfile settings = EditableProfile;
            cellSize = Mathf.Max(
                settings.separation.IsActive ? settings.separation.radius : 0f,
                Mathf.Max(settings.alignment.IsActive ? settings.alignment.radius : 0f,
                    settings.cohesion.IsActive ? settings.cohesion.radius : 0f));
            if (cellSize > 0f)
                BuildNeighborhood();

            simulationTime += dt;
            bool avoid = environment != null && settings.obstacleAvoidance.IsActive;
            bool contain = environment != null && settings.boundary.IsActive;
            IFlockSteeringSource external = steeringSource != null && steeringSource.isActiveAndEnabled
                ? steeringSource as IFlockSteeringSource : null;
            IFlockPoseConstraint constraint = ActiveConstraint;
            float maxSpeed = Mathf.Max(0.01f, settings.maximumSpeed);
            float minSpeed = Mathf.Clamp(settings.minimumSpeed, 0f, maxSpeed);
            for (int i = 0; i < Count; i++)
            {
                Body body = current[i];
                body.pinned = false;
                if (constraint != null && constraint.UpdateExisting(i, dt, ref body.position, ref body.velocity))
                {
                    body.pinned = constraint.TryGetAnchor(i, out _);
                    next[i] = body;
                    continue;
                }

                float speed = body.velocity.magnitude;
                Vector3 heading = speed > 0.0001f ? body.velocity / speed : Vector3.forward;
                Vector3 force = cellSize > 0f ? NeighborSteering(i, body, settings) : Vector3.zero;
                if (settings.wander.IsActive)
                    force += WanderSteering(body, heading, settings);

                int turnSide = (i & 1) == 0 ? 1 : -1;
                if (avoid)
                    force += environment.ObstacleSteering(body.position, heading, settings.obstacleAvoidance.radius, turnSide)
                        * settings.obstacleAvoidance.weight;
                if (contain)
                    force += environment.BoundarySteering(body.position, settings.boundary.radius) * settings.boundary.weight;

                if (external != null)
                    force += external.SampleSteering(body.position);

                force = Vector3.ClampMagnitude(force, settings.maximumAcceleration);
                Vector3 desired = body.velocity + force * dt;
                if (desired.sqrMagnitude < 0.000001f)
                    desired = heading * minSpeed;
                Vector3 direction = Vector3.RotateTowards(heading, desired.normalized,
                    settings.turnDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
                float cruise = Mathf.Clamp(settings.cruiseSpeed, minSpeed, maxSpeed);
                float newSpeed = Mathf.Lerp(desired.magnitude, cruise, 1f - Mathf.Exp(-settings.speedRecovery * dt));
                body.velocity = direction * Mathf.Clamp(newSpeed, minSpeed, maxSpeed);

                body.position = avoid
                    ? environment.AdvancePastObstacles(body.position, ref body.velocity, dt, turnSide)
                    : body.position + body.velocity * dt;
                if (contain)
                    environment.Contain(ref body.position, ref body.velocity);

                if (constraint != null)
                    body.pinned = constraint.TryConstrain(i, dt, ref body.position, ref body.velocity);
                next[i] = body;
            }
            (current, next) = (next, current);
        }

        private Vector3 WanderSteering(Body body, Vector3 heading, FlockProfile settings)
        {
            float t = simulationTime * settings.wanderFrequency;
            Vector3 noise = new(
                Mathf.Sin(t * 1.13f + body.phase),
                Mathf.Sin(t * 0.87f + body.phase * 2.13f) * 0.60f,
                Mathf.Cos(t * 1.21f + body.phase * 1.71f));
            float sway = Mathf.Sin(simulationTime * settings.swayFrequency + body.phase) * settings.swayAmount;
            Vector3 offset = Vector3.ProjectOnPlane(noise, heading) * settings.wander.radius;
            offset += Vector3.Cross(Vector3.up, heading) * sway * settings.wander.radius;
            return (heading * 0.28f + offset).normalized * settings.wander.weight;
        }

        private void BuildNeighborhood()
        {
            cellHeads.Clear();
            for (int i = 0; i < Count; i++)
            {
                if (current[i].pinned && ActiveConstraint != null)
                    continue;
                Vector3Int cell = CellAt(current[i].position);
                nextInCell[i] = cellHeads.TryGetValue(cell, out int previous) ? previous : -1;
                cellHeads[cell] = i;
            }
        }

        private Vector3Int CellAt(Vector3 point)
        {
            return Vector3Int.FloorToInt(point / cellSize);
        }

        private Vector3 NeighborSteering(int index, Body body, FlockProfile settings)
        {
            Vector3Int center = CellAt(body.position);
            Vector3 separation = Vector3.zero;
            Vector3 velocitySum = Vector3.zero;
            Vector3 nearbyOffsetSum = Vector3.zero;
            int facingCount = 0;
            int cohesionCount = 0;
            float separationSquared = settings.separation.IsActive ? settings.separation.radius * settings.separation.radius : 0f;
            float alignmentSquared = settings.alignment.IsActive ? settings.alignment.radius * settings.alignment.radius : 0f;
            float cohesionSquared = settings.cohesion.IsActive ? settings.cohesion.radius * settings.cohesion.radius : 0f;

            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                if (!cellHeads.TryGetValue(center + new Vector3Int(x, y, z), out int neighbor))
                    continue;

                for (; neighbor >= 0; neighbor = nextInCell[neighbor])
                {
                    if (neighbor == index)
                        continue;

                    Vector3 offset = current[neighbor].position - body.position;
                    float squared = offset.sqrMagnitude;
                    if (squared < separationSquared)
                    {
                        float distance = Mathf.Sqrt(squared);
                        Vector3 away = distance > 0.0001f ? -offset / distance : Vector3.right * (index < neighbor ? -1 : 1);
                        separation += away * (1f - distance / settings.separation.radius);
                    }

                    if (squared < alignmentSquared)
                    {
                        velocitySum += current[neighbor].velocity;
                        facingCount++;
                    }

                    if (squared < cohesionSquared)
                    {
                        nearbyOffsetSum += offset;
                        cohesionCount++;
                    }
                }
            }

            Vector3 force = Vector3.ClampMagnitude(separation, 1f) * settings.separation.weight;
            if (facingCount > 0)
                force += (velocitySum / facingCount - body.velocity) * settings.alignment.weight;
            if (cohesionCount > 0)
                force += Vector3.ClampMagnitude(nearbyOffsetSum / (cohesionCount * settings.cohesion.radius), 1f)
                    * settings.cohesion.weight;
            return force;
        }

        private void OnDestroy()
        {
            if (runtimeProfile != null)
                Destroy(runtimeProfile);
        }
    }
}
