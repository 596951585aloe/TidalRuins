using UnityEngine;
using UnityEngine.Events;

namespace DiatomDemo.M02
{
    [AddComponentMenu("Diatom/M02/Field Charge Response")]
    [DisallowMultipleComponent]
    public sealed class FieldChargeResponse : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float threshold = 1.45f;
        [SerializeField, Min(0f)] private float chargeRate = 1f;
        [SerializeField, Min(0f)] private float decayOutsideField = 0.15f;
        [SerializeField] private UnityEvent onThresholdReached = new();
        [SerializeField] private UnityEvent onReset = new();

        public float Charge { get; private set; }
        public bool Triggered { get; private set; }
        public UnityEvent ThresholdReached => onThresholdReached;
        public UnityEvent ResetPerformed => onReset;

        private void Update()
        {
            if (Triggered)
                return;

            float strength = SpatialInfluenceField.SampleAll(transform.position).Strength;
            float change = strength > 0.0001f ? strength * chargeRate : -decayOutsideField;
            Charge = Mathf.Clamp(Charge + change * Time.deltaTime, 0f, threshold);
            if (Charge < threshold)
                return;

            Triggered = true;
            onThresholdReached.Invoke();
        }

        [ContextMenu("Reset Charge")]
        public void ResetCharge()
        {
            if (!Application.isPlaying)
                return;

            Charge = 0f;
            Triggered = false;
            onReset.Invoke();
        }
    }
}
