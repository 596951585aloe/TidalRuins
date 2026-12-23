using System;
using DiatomDemo.M01;
using DiatomDemo.M03;
using UnityEngine;
using UnityEngine.Events;

namespace DiatomDemo.L01
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Diatom/L01/Colony Sensor")]
    public sealed class ColonySensor : MonoBehaviour
    {
        private enum CountMode { Attached, InsideArea }

        [SerializeField] private SpeciesId species;
        [SerializeField] private CountMode countMode;
        [SerializeField] private AttachableSurface surface;
        [SerializeField] private BoxCollider region;
        [SerializeField] private FlockGroup[] groups = Array.Empty<FlockGroup>();
        [SerializeField, Min(1)] private int targetCount = 10;
        [SerializeField, Min(0.1f)] private float holdSeconds = 3f;
        [SerializeField] private bool latch = true;
        [SerializeField] private UnityEvent onActivated = new();
        [SerializeField] private UnityEvent onReset = new();

        private const float Interval = 0.1f;
        private float held;
        private float nextSample;
        private float lastSample;
        private bool wasAtTarget;

        public int Count { get; private set; }
        public int TargetCount => targetCount;
        public float HoldSeconds => holdSeconds;
        public bool Activated { get; private set; }
        public float Progress => Activated ? 1f : Mathf.Clamp01(held / holdSeconds);
        public UnityEvent Activation => onActivated;
        public UnityEvent ResetEvent => onReset;

        private void OnEnable()
        {
            nextSample = lastSample = Time.time;
        }

        private void Update()
        {
            float now = Time.time;
            if (now < nextSample)
                return;

            float elapsed = Mathf.Min(now - lastSample, Interval * 2f);
            lastSample = now;
            nextSample = now + Interval;
            Count = Measure();
            if (Activated && latch)
                return;

            if (Count < targetCount)
            {
                held = 0f;
                wasAtTarget = false;
                if (Activated)
                {
                    Activated = false;
                    onReset.Invoke();
                }
                return;
            }

            if (wasAtTarget)
                held += elapsed;
            wasAtTarget = true;
            if (held >= holdSeconds && !Activated)
            {
                Activated = true;
                onActivated.Invoke();
            }
        }

        public void ResetSensor()
        {
            held = 0f;
            wasAtTarget = false;
            Count = 0;
            Activated = false;
            nextSample = lastSample = Time.time;
            onReset.Invoke();
        }

        private int Measure()
        {
            if (countMode == CountMode.Attached)
                return surface != null ? surface.CountOccupied(species) : 0;

            if (region == null || !region.enabled)
                return 0;

            int count = 0;
            Transform frame = region.transform;
            Vector3 half = region.size * 0.5f;
            foreach (FlockGroup group in groups)
            {
                if (group == null || !group.isActiveAndEnabled || group.Species != species)
                    continue;

                FlockMotion motion = group.Motion;
                for (int i = 0; i < motion.Count; i++)
                {
                    Vector3 local = frame.InverseTransformPoint(motion.RenderPosition(i)) - region.center;
                    if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z)
                        count++;
                }
            }
            return count;
        }
    }
}
