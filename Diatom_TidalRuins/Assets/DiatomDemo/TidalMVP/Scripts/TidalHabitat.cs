using System.Collections.Generic;
using DiatomDemo.M01;
using DiatomDemo.M02;
using DiatomDemo.M03;
using UnityEngine;

namespace DiatomDemo.TidalMVP
{
    // Wrap M03 only for this scene. Resting on a dry bed is not an attachment.
    public sealed class TidalHabitat : MonoBehaviour, IFlockPoseConstraint
    {
        private readonly List<Collider> beds = new();
        private SurfaceAttachment attachment;
        internal AttachableSurface SealedSurface { get; set; }
        private Vector3[] stepStart;
        private FlockEnvironment env;
        private float level, radius, skin, highestBed;
        private bool checkBed;

        internal void Initialize(FlockMotion motion, SurfaceAttachment existing, Transform basin, float swimBottom)
        {
            attachment = existing;
            env = motion.Environment;
            highestBed = float.NegativeInfinity;
            if (basin)
            {
                foreach (var surface in basin.GetComponentsInChildren<Collider>())
                {
                    if (surface.isTrigger || surface.bounds.max.y > swimBottom) continue;
                    beds.Add(surface);
                    highestBed = Mathf.Max(highestBed, surface.bounds.max.y);
                }
            }

            motion.Configure(motion.BaseProfile, motion.Environment, motion.GetComponent<FieldFlockAdapter>(), this);
        }

        internal void SetWater(float waterLevel, float agentRadius, float clearance)
        {
            level = waterLevel;
            radius = agentRadius;
            skin = clearance;
            checkBed = env.transform.position.y - env.HalfExtents.y <= highestBed + skin;
        }

        private float Bottom(Vector3 p)
        {
            float bed = float.NegativeInfinity;
            // Sample only basin geometry. Gates, handles and the player are not terrain.
            foreach (var surface in beds)
            {
                if (!surface || !surface.enabled || !surface.gameObject.activeInHierarchy) continue;
                Bounds bounds = surface.bounds;
                if (p.x < bounds.min.x || p.x > bounds.max.x || p.z < bounds.min.z || p.z > bounds.max.z)
                    continue;
                var ray = new Ray(new Vector3(p.x, bounds.max.y + .1f, p.z), Vector3.down);
                if (surface.Raycast(ray, out var hit, bounds.size.y + .2f))
                    bed = Mathf.Max(bed, hit.point.y);
            }
            // Missing geometry means open water, never an invisible shelf.
            return bed;
        }

        private bool RestOnBed(ref Vector3 position, ref Vector3 velocity, bool moving = false)
        {
            if (!checkBed) return false;
            float minY = Bottom(position) + radius + skin;
            if (moving && (level <= minY + radius || position.y + radius < minY)) return true;
            if (level <= minY + radius)
            {
                position.y = minY;
                velocity = Vector3.zero;
                return true;
            }
            if (position.y < minY)
            {
                position.y = minY;
                velocity.y = Mathf.Max(0f, velocity.y);
            }
            return false;
        }

        public void ResetAgents(int count, int seed)
        {
            if (stepStart == null || stepStart.Length != count) stepStart = new Vector3[count];
            attachment.ResetAgents(count, seed);
        }

        public bool UpdateExisting(int index, float step, ref Vector3 position, ref Vector3 velocity)
        {
            // Existing anchors take precedence. Dry agents skip steering and obstacle integration.
            if (SealedSurface && attachment.TryGetContact(index, out var surface, out _) &&
                surface == SealedSurface && attachment.TryGetAnchor(index, out position))
            {
                velocity = Vector3.zero;
                return true;
            }
            if (attachment.UpdateExisting(index, step, ref position, ref velocity)) return true;
            // Keep free swimmers inside the moving water volume even with boundary steering disabled.
            if (position.y > level - radius) env.Contain(ref position, ref velocity);
            if (RestOnBed(ref position, ref velocity)) return true;
            if (checkBed) stepStart[index] = position;
            return false;
        }

        public bool TryConstrain(int index, float step, ref Vector3 position, ref Vector3 velocity)
        {
            if (position.y > level - radius) env.Contain(ref position, ref velocity);
            // Only a falling tide can strand an agent. Swimming cannot climb a dry bank.
            if (RestOnBed(ref position, ref velocity, moving: true))
            {
                position = stepStart[index];
                velocity = new Vector3(-velocity.x, velocity.y, -velocity.z);
                return false;
            }
            return !SealedSurface && attachment.TryConstrain(index, step, ref position, ref velocity);
        }

        public bool TryGetAnchor(int index, out Vector3 position) => attachment.TryGetAnchor(index, out position);
    }
}
