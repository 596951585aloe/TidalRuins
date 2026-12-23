using UnityEngine;

namespace DiatomDemo.M02
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpatialInfluenceField))]
    public sealed class SpatialFieldVisual : MonoBehaviour
    {
        [Header("Particles")]
        [SerializeField] private ParticleSystem particles;
        [SerializeField, Range(8, 96)] private int particleCount = 48;
        [SerializeField] private Vector2 sizeRange = new(0.018f, 0.039f);
        [SerializeField] private Vector2 lifetimeRange = new(2.8f, 5.3f);
        [SerializeField, Min(0f)] private float motionScale = 1.75f;
        [SerializeField] private int seed = 87;

        [Header("Guides")]
        [SerializeField] private LineRenderer[] rangeRings;
        [SerializeField] private LineRenderer[] arrows;
        [SerializeField] private Renderer[] indicators;
        [SerializeField] private bool showRange = true;
        [SerializeField] private bool showArrows = true;
        [SerializeField, Range(20, 72)] private int ringSteps = 48;
        [SerializeField, Min(0.001f)] private float arrowLength = 0.19f;
        [SerializeField, Range(0f, 1f)] private float inactiveBrightness = 0.28f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Vector3[] GuideDirections = { Vector3.right, Vector3.up, Vector3.forward };
        private SpatialInfluenceField field;
        private ParticleSystemRenderer particleRenderer;
        private ParticleSystem.Particle[] particlesBuffer;
        private MaterialPropertyBlock colorBlock;
        private System.Random random;
        private Color lastColor;
        private bool previousOn;
        private Vector3 cachedCenter;
        private float cachedRadius = -1f;
        private int cachedRingSteps;
        private int activeParticleCount;

        private void Awake()
        {
            field = GetComponent<SpatialInfluenceField>();
            particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
            colorBlock = new MaterialPropertyBlock();
            random = new System.Random(seed);
            particlesBuffer = new ParticleSystem.Particle[96];

            var main = particles.main;
            main.maxParticles = particlesBuffer.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.enabled = false;
            particles.Play(true);
            // Use the normal billboard renderer. Positions follow the exact same sampler as the responders.
            particles.Pause(true);
        }

        private void LateUpdate()
        {
            bool on = field.FieldEnabled;
            if (on != previousOn || field.Color != lastColor || cachedRadius < 0f)
                RefreshTint(on);

            RefreshRange();
            RefreshArrows(on);
            int visibleCount = Mathf.Clamp(particleCount, 0, particlesBuffer.Length);
            particleRenderer.enabled = on;
            if (on)
            {
                AnimateParticles(visibleCount);
                activeParticleCount = visibleCount;
            }
            else if (previousOn)
            {
                particles.Clear(true);
                activeParticleCount = 0;
            }

            previousOn = on;
        }

        private void AnimateParticles(int count)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 center = field.transform.position;
            float radius = field.Radius;
            for (int i = 0; i < count; i++)
            {
                ParticleSystem.Particle particle = particlesBuffer[i];
                Vector3 offset = particle.position - center;
                bool initial = i >= activeParticleCount;
                bool converged = field.Kind == FieldKind.Attraction && offset.sqrMagnitude < radius * radius * 0.0064f;
                if (initial || particle.remainingLifetime <= dt || offset.sqrMagnitude > radius * radius || converged)
                    particle = Spawn(initial);

                Vector3 vector = field.Sample(particle.position).Vector;
                particle.velocity = vector * motionScale;
                particle.position += particle.velocity * dt;
                particle.remainingLifetime = Mathf.Max(0.001f, particle.remainingLifetime - dt);
                float age = 1f - particle.remainingLifetime / particle.startLifetime;
                Color color = field.Color;
                color.a *= Mathf.Min(Mathf.Clamp01(age * 7f), Mathf.Clamp01((1f - age) * 5f));
                particle.startColor = color;
                particlesBuffer[i] = particle;
            }
            particles.SetParticles(particlesBuffer, count);
        }

        private ParticleSystem.Particle Spawn(bool initial)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float y = (float)random.NextDouble() * 2f - 1f;
            float horizontal = Mathf.Sqrt(1f - y * y);
            Vector3 ray = new(Mathf.Cos(angle) * horizontal, y, Mathf.Sin(angle) * horizontal);
            float fraction = field.Kind switch
            {
                FieldKind.Attraction => Between(0.46f, 0.88f),
                FieldKind.Repulsion => Between(0.10f, 0.48f),
                _ => Between(0.19f, 0.91f)
            };

            if (!initial && field.Kind == FieldKind.Current)
            {
                Vector3 axis = field.Axis;
                ray -= axis * (2f * Mathf.Max(0f, Vector3.Dot(ray, axis)));
            }

            float lifespan = Mathf.Max(0.15f, Between(lifetimeRange.x, lifetimeRange.y));
            return new ParticleSystem.Particle
            {
                position = field.transform.position + ray * (fraction * field.Radius),
                startSize = Mathf.Max(0.003f, Between(sizeRange.x, sizeRange.y)),
                startLifetime = lifespan,
                remainingLifetime = lifespan * (initial ? Between(0.28f, 0.85f) : 1f),
                randomSeed = (uint)random.Next(1, int.MaxValue)
            };
        }

        private void RefreshRange()
        {
            Vector3 center = field.transform.position;
            float radius = field.Radius;
            int steps = Mathf.Max(20, ringSteps);
            bool geometryChanged = center != cachedCenter || radius != cachedRadius || steps != cachedRingSteps;
            for (int axis = 0; axis < rangeRings.Length; axis++)
            {
                LineRenderer ring = rangeRings[axis];
                ring.enabled = showRange;
                if (!geometryChanged)
                    continue;

                ring.positionCount = steps;
                for (int i = 0; i < steps; i++)
                {
                    float angle = (float)i / steps * Mathf.PI * 2f;
                    float x = Mathf.Cos(angle) * radius;
                    float y = Mathf.Sin(angle) * radius;
                    Vector3 offset = axis switch
                    {
                        0 => new Vector3(x, y, 0f),
                        1 => new Vector3(x, 0f, y),
                        _ => new Vector3(0f, x, y)
                    };
                    ring.SetPosition(i, center + offset);
                }
            }
            cachedCenter = center;
            cachedRadius = radius;
            cachedRingSteps = steps;
        }

        private void RefreshArrows(bool on)
        {
            for (int i = 0; i < arrows.Length; i++)
            {
                Vector3 start = field.transform.position
                    + field.transform.TransformDirection(GuideDirections[i % GuideDirections.Length]) * (field.Radius * 0.50f);
                Vector3 vector = field.Sample(start).Vector;
                LineRenderer arrow = arrows[i];
                arrow.enabled = showArrows && on && vector.sqrMagnitude > 0.00001f;
                if (!arrow.enabled)
                    continue;

                Vector3 direction = vector.normalized;
                float length = Mathf.Min(arrowLength, field.Radius * 0.40f);
                Vector3 tip = start + direction * length;
                Vector3 cross = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.95f ? Vector3.up : Vector3.right);
                Vector3 wing = cross.normalized * (length * 0.25f);
                Vector3 neck = tip - direction * (length * 0.32f);
                arrow.positionCount = 5;
                arrow.SetPosition(0, start);
                arrow.SetPosition(1, tip);
                arrow.SetPosition(2, neck + wing);
                arrow.SetPosition(3, tip);
                arrow.SetPosition(4, neck - wing);
            }
        }

        private void RefreshTint(bool on)
        {
            lastColor = field.Color;
            Color dimmed = lastColor * (on ? 0.64f : inactiveBrightness);
            dimmed.a = 1f;
            colorBlock.SetColor(BaseColor, dimmed);
            foreach (LineRenderer ring in rangeRings)
                ring.SetPropertyBlock(colorBlock);

            Color tint = on ? lastColor : dimmed;
            colorBlock.SetColor(BaseColor, tint);
            foreach (LineRenderer arrow in arrows)
                arrow.SetPropertyBlock(colorBlock);
            foreach (Renderer item in indicators)
                item.SetPropertyBlock(colorBlock);
        }

        private float Between(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
