using TMPro;
using UnityEngine;

namespace DiatomDemo.L01
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class ColonyFeedback : MonoBehaviour
    {
        [SerializeField] private ColonySensor sensor;
        [SerializeField] private Renderer lamp;
        [SerializeField] private Transform fill;
        [SerializeField] private TMP_Text debugLabel;
        [SerializeField] private Color accent = Color.cyan;
        [SerializeField, Min(150f)] private float note = 440f;

        private readonly int tint = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock properties;
        private AudioSource source;
        private AudioClip clip;
        private Vector3 fullSize;
        private int lastCount = -1;
        private int lastTenths = -1;
        private bool lastActivated;

        private void Awake()
        {
            properties = new MaterialPropertyBlock();
            source = GetComponent<AudioSource>();
            if (fill != null)
                fullSize = fill.localScale;
        }

        private void Update()
        {
            int tenths = Mathf.FloorToInt(sensor.Progress * 30f);
            if (sensor.Count == lastCount && tenths == lastTenths && sensor.Activated == lastActivated)
                return;

            lastCount = sensor.Count;
            lastTenths = tenths;
            lastActivated = sensor.Activated;
            if (lamp != null)
            {
                properties.SetColor(tint, Color.Lerp(accent * 0.19f, accent, Mathf.Max(
                    Mathf.Clamp01((float)sensor.Count / sensor.TargetCount) * 0.63f, sensor.Progress)));
                lamp.SetPropertyBlock(properties);
            }
            if (fill != null)
                fill.localScale = new Vector3(fullSize.x * Mathf.Max(0.02f, sensor.Progress), fullSize.y, fullSize.z);
            if (debugLabel != null)
                debugLabel.SetText("{0:0}/{1:0}   {2:0.0}s", sensor.Count, sensor.TargetCount,
                    sensor.Progress * sensor.HoldSeconds);
        }

        public void PlayActivation()
        {
            if (clip == null)
            {
                const int sampleRate = 22050;
                const int length = 9400;
                float[] samples = new float[length];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / sampleRate;
                    float envelope = Mathf.Min(1f, t * 55f) * Mathf.Pow(1f - (float)i / length, 2f);
                    samples[i] = envelope * (Mathf.Sin(t * note * Mathf.PI * 2f) * 0.23f
                        + Mathf.Sin(t * note * Mathf.PI * 3f) * 0.065f);
                }
                clip = AudioClip.Create("L01 activation", length, 1, sampleRate, false);
                clip.SetData(samples, 0);
            }
            source.PlayOneShot(clip);
        }

        private void OnDestroy()
        {
            if (clip != null) Destroy(clip);
        }
    }
}
