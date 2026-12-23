using UnityEngine;

namespace DiatomDemo.M01
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Diatom/M01/Flock Target Attraction")]
    public sealed class FlockTargetAttraction : MonoBehaviour, IFlockSteeringSource
    {
        [SerializeField] private MonoBehaviour ambientSteering;
        [SerializeField, Min(0f)] private float strength = 4.5f;
        [SerializeField, Min(0.02f)] private float approachDistance = 0.17f;

        public Collider CurrentTarget { get; private set; }

        public void ToggleTarget(Collider target)
        {
            CurrentTarget = CurrentTarget == target ? null : target;
        }

        public void ClearTarget() => CurrentTarget = null;

        public Vector3 SampleSteering(Vector3 position)
        {
            Vector3 force = ambientSteering != null && ambientSteering != this && ambientSteering.isActiveAndEnabled
                && ambientSteering is IFlockSteeringSource ambient
                ? ambient.SampleSteering(position) : Vector3.zero;

            if (CurrentTarget == null || !CurrentTarget.enabled || !CurrentTarget.gameObject.activeInHierarchy)
                return force;

            Vector3 toward = CurrentTarget.ClosestPoint(position) - position;
            return force + toward / Mathf.Max(approachDistance, toward.magnitude) * strength;
        }
    }
}
