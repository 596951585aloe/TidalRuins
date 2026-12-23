using UnityEngine;

namespace DiatomDemo.Feedback
{
    [RequireComponent(typeof(HapticManager))]
    public sealed class FeedbackRoot : MonoBehaviour
    {
        public FeedbackProfile ambience, water, ui, interaction, warning;
        public HapticManager Haptics { get; private set; }
        readonly AudioSource[] pool = new AudioSource[8];
        AudioSource bed, flow, prompt;
        float waterGain;

        internal AudioSource Voice(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform,false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.maxDistance = 12;
            return s;
        }

        void Awake()
        {
            Haptics = GetComponent<HapticManager>();
            bed = Voice("Ambience");
            flow = Voice("Water");
            prompt = Voice("UI");
            for (int i=0;i<pool.Length;i++) pool[i] = Voice("Voice " + i);
        }

        internal static void StartVoice(AudioSource s, FeedbackProfile p, Vector3 position, bool loop)
        {
            if (!p || p.clips == null || p.clips.Length == 0) return;
            var clip = p.clips[Random.Range(0,p.clips.Length)];
            if (!clip) return;
            s.transform.position = position;
            s.outputAudioMixerGroup = p.group;
            s.spatialBlend = p.spatialBlend;
            s.volume = p.volume;
            s.pitch = 1 + Random.Range(-p.pitchVariation,p.pitchVariation);
            s.clip = clip;
            s.loop = loop;
            s.Play();
        }

        void OnEnable() => StartVoice(bed,ambience,transform.position,true);
        public void SetWater(float gain, float pitch = 1)
        {
            waterGain = Mathf.Clamp01(gain);
            if (flow && waterGain > 0) flow.pitch = pitch;
        }

        public void SetAmbience(float gain, float dt)
        {
            if (bed && ambience)
                bed.volume = Mathf.MoveTowards(bed.volume,ambience.volume * Mathf.Clamp01(gain),dt*.3f);
        }
        void Update()
        {
            if (!water || (waterGain == 0 && !flow.isPlaying)) return;
            if (!flow.isPlaying)
            {
                float pitch = flow.pitch;
                StartVoice(flow,water,transform.position,true);
                flow.pitch = pitch;
                flow.volume = 0;
            }
            flow.volume = Mathf.MoveTowards(flow.volume,waterGain * water.volume,Time.unscaledDeltaTime);
            if (flow.volume == 0 && waterGain == 0) flow.Stop();
        }

        public void Play(FeedbackProfile p, Vector3 position, FeedbackHand hand = FeedbackHand.None)
        {
            if (!p || !isActiveAndEnabled) return;
            Haptics.Play(p, hand);
            if (p.spatialBlend == 0) StartVoice(prompt,p,position,false);
            else foreach (var voice in pool)
            {
                if (voice.isPlaying) continue;
                StartVoice(voice,p,position,false);
                break;
            }
        }

        public void ResetFeedback()
        {
            if (TryGetComponent<TidalSoundscape>(out var zones)) zones.Silence();
            SetWater(0);
            flow.Stop();
            prompt.Stop();
            foreach (var s in pool) s.Stop();
            Haptics.Cancel();
        }
        void OnDisable() { ResetFeedback(); bed.Stop(); }

        [ContextMenu("Preview/UI")] void PreviewUI() { if(Application.isPlaying) Play(ui,transform.position); }
        [ContextMenu("Preview/Left")] void TestLeft() { if(Application.isPlaying) Play(warning,transform.position,FeedbackHand.Left); }
        [ContextMenu("Preview/Right")] void TestRight() { if(Application.isPlaying) Play(warning,transform.position,FeedbackHand.Right); }
    }
}
