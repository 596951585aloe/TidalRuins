using System;
using UnityEngine;

namespace DiatomDemo.M03
{
    public enum AttachmentState { Free, Attached, Detached }

    public readonly struct AttachmentChange
    {
        public readonly int AgentIndex;
        public readonly AttachableSurface Surface;
        public readonly SurfaceContact Contact;

        public AttachmentChange(int index, AttachableSurface surface, SurfaceContact contact)
        {
            AgentIndex = index;
            Surface = surface;
            Contact = contact;
        }
    }

    public interface IAttachmentDisturbance
    {
        float SampleForce(Vector3 position);
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Diatom/M03/Surface Attachment")]
    public sealed class SurfaceAttachment : MonoBehaviour, M01.IFlockPoseConstraint
    {
        [SerializeField, Range(0f, 2f)] private float organismAffinity = 1f;
        [SerializeField, Min(0f)] private float organismRetention = 1f;
        [Tooltip("Each free agent makes one attempt per interval. Surface probabilities are per attempt.")]
        [SerializeField, Min(0.04f)] private float probeInterval = 0.17f;
        [SerializeField, Min(0.04f)] private float reattachmentCooldown = 1.6f;
        [SerializeField, Min(0f)] private float releaseSpeed = 0.46f;
        [SerializeField, Min(0.005f)] private float releaseClearance = 0.045f;
        [Tooltip("Optional component implementing IAttachmentDisturbance.")]
        [SerializeField] private MonoBehaviour disturbanceSource;

        private struct Agent
        {
            public AttachmentState State;
            public float ProbeRemaining;
            public float Cooldown;
            public AttachableSurface Surface;
            public SurfaceReservation Reservation;
            public Vector3 LastNormal;
        }

        private Agent[] agents = Array.Empty<Agent>();
        private int count;
        private System.Random random;
        private M01.FlockGroup group;

        private void Awake() => group = GetComponent<M01.FlockGroup>();

        public event Action<AttachmentChange> Attached;
        public event Action<AttachmentChange> Detached;

        public AttachmentState StateAt(int index)
        {
            return index >= 0 && index < count ? agents[index].State : AttachmentState.Free;
        }

        public void ResetAgents(int newCount, int seed)
        {
            Clear();
            count = newCount;
            if (agents.Length < count)
                agents = new Agent[count];
            random = new System.Random(unchecked(seed * 397 ^ 1907));
            for (int i = 0; i < count; i++)
                agents[i] = new Agent { ProbeRemaining = (float)random.NextDouble() * probeInterval };
        }

        public bool UpdateExisting(int index, float step, ref Vector3 position, ref Vector3 velocity)
        {
            if (index >= count)
                return false;

            ref Agent agent = ref agents[index];
            if (agent.State == AttachmentState.Detached)
            {
                agent.Cooldown -= step;
                if (agent.Cooldown <= 0f)
                    agent.State = AttachmentState.Free;
                return false;
            }

            if (agent.State != AttachmentState.Attached)
                return false;

            if (TryGetPose(index, out Vector3 anchor, out Vector3 normal, out _))
            {
                position = anchor;
                agent.LastNormal = normal;
                float force = disturbanceSource != null && disturbanceSource.isActiveAndEnabled
                    && disturbanceSource is IAttachmentDisturbance source ? source.SampleForce(anchor) : 0f;
                if (force <= 0.0001f || force <= agent.Surface.BreakForce * organismRetention)
                {
                    velocity = Vector3.zero;
                    return true;
                }
            }

            EndAttachment(index, ref agent, ref position, ref velocity);
            return true;
        }

        public bool TryConstrain(int index, float step, ref Vector3 position, ref Vector3 velocity)
        {
            if (index >= count)
                return false;

            ref Agent agent = ref agents[index];
            if (agent.State != AttachmentState.Free || organismAffinity <= 0f)
                return false;

            agent.ProbeRemaining -= step;
            if (agent.ProbeRemaining > 0f)
                return false;

            agent.ProbeRemaining += Mathf.Max(step, probeInterval);
            SpeciesId species = group != null ? group.Species : SpeciesId.Unspecified;
            AttachableSurface candidate = null;
            SurfaceContact contact = default;
            float nearest = float.PositiveInfinity;
            foreach (AttachableSurface surface in AttachableSurface.Active)
            {
                if (surface.TryNearby(position, nearest, species, out SurfaceContact hit))
                {
                    candidate = surface;
                    contact = hit;
                    nearest = hit.Distance;
                }
            }

            if (candidate == null || random.NextDouble() >= Mathf.Clamp01(candidate.Probability * organismAffinity)
                || !candidate.TryReserve(contact, species, out SurfaceReservation reservation))
                return false;

            agent.Surface = candidate;
            agent.Reservation = reservation;
            agent.State = AttachmentState.Attached;
            candidate.WorldPose(contact, out position, out agent.LastNormal, out _);
            position += agent.LastNormal * candidate.Offset;
            velocity = Vector3.zero;
            Attached?.Invoke(new AttachmentChange(index, candidate, contact));
            return true;
        }

        public bool TryGetAnchor(int index, out Vector3 position)
        {
            return TryGetPose(index, out position, out _, out _);
        }

        public bool TryGetContact(int index, out AttachableSurface surface, out SurfaceContact contact)
        {
            surface = null;
            contact = default;
            if (index < 0 || index >= count)
                return false;

            Agent agent = agents[index];
            if (agent.State != AttachmentState.Attached || agent.Surface == null
                || !agent.Surface.IsReserved(agent.Reservation))
                return false;

            surface = agent.Surface;
            contact = agent.Reservation.Contact;
            return true;
        }

        public bool TryGetPose(int index, out Vector3 position, out Vector3 normal, out Vector3 tangent)
        {
            position = normal = tangent = Vector3.zero;
            if (!TryGetContact(index, out AttachableSurface surface, out SurfaceContact contact))
                return false;

            surface.WorldPose(contact, out position, out normal, out tangent);
            position += normal * surface.Offset;
            return true;
        }

        private void EndAttachment(int index, ref Agent agent, ref Vector3 position, ref Vector3 velocity)
        {
            AttachableSurface surface = agent.Surface;
            SurfaceContact contact = agent.Reservation.Contact;
            if (surface != null)
                surface.Release(agent.Reservation);

            Vector3 outward = agent.LastNormal.sqrMagnitude > 0.0001f ? agent.LastNormal : Vector3.up;
            position += outward * releaseClearance;
            velocity = outward * releaseSpeed;
            agent.Surface = null;
            agent.State = AttachmentState.Detached;
            agent.Cooldown = reattachmentCooldown;
            agent.ProbeRemaining = probeInterval;
            Detached?.Invoke(new AttachmentChange(index, surface, contact));
        }

        private void OnDisable() => Clear();

        private void Clear()
        {
            for (int i = 0; i < count; i++)
            {
                if (agents[i].Surface != null)
                    agents[i].Surface.Release(agents[i].Reservation);
                agents[i] = default;
            }
        }
    }
}
