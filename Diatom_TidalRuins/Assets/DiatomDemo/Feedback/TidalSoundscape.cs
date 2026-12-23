using UnityEngine;

namespace DiatomDemo.Feedback
{
    [DisallowMultipleComponent, RequireComponent(typeof(FeedbackRoot))]
    public sealed class TidalSoundscape : MonoBehaviour
    {
        public Transform poolAnchor;
        public Collider sillBed;
        public FeedbackProfile pool, shallows, colony, calls;
        [Min(1)] public int denseCount = 20;
        [Min(.01f)] public float fullFlowSpeed = .22f;
        [Min(1)] public float radius = 6;
        [Min(.05f)] public float fadeSeconds = .55f;

        FeedbackRoot root;
        AudioSource spring, shore, reef, call;
        float callTimer, lastTick;
        int previousCount;

        void Awake()
        {
            root = GetComponent<FeedbackRoot>();
            spring = Local("Source pool");
            shore = Local("Shallow sill");
            reef = Local("Colony bubbles");
            call = Local("Colony call");
        }

        AudioSource Local(string label)
        {
            var s = root.Voice(label);
            // Gain includes smooth distance attenuation. Keep Unity's directional panning.
            s.rolloffMode = AudioRolloffMode.Custom;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff,AnimationCurve.Linear(0,1,1,1));
            return s;
        }

        float DistanceGain(Vector3 ear,Vector3 point)
        {
            float t = Mathf.InverseLerp(.8f,radius,Vector3.Distance(ear,point));
            return 1 - Mathf.SmoothStep(0,1,t);
        }

        void Layer(AudioSource s, FeedbackProfile p, Vector3 point, float gain, float pitch, float dt)
        {
            if (!p) { s.Stop(); return; }
            if (!s.isPlaying)
            {
                if (gain <= .001f) return;
                FeedbackRoot.StartVoice(s,p,point,true);
                s.volume = 0;
            }
            s.transform.position = point;
            s.pitch = pitch;
            s.volume = Mathf.MoveTowards(s.volume,p.volume * gain,p.volume * dt / fadeSeconds);
            if (s.volume <= 0 && gain <= .001f) s.Stop();
        }

        public void Mix(Vector3 ear, float level, float tide, float velocity, int count,
            Vector3 center, bool formed, float dt)
        {
            if (!isActiveAndEnabled || !root.isActiveAndEnabled) return;
            lastTick = Time.time;
            float speed = Mathf.Clamp01(Mathf.Abs(velocity) / fullFlowSpeed);
            root.SetWater(speed,velocity < 0 ? .91f : 1.06f);
            root.SetAmbience(Mathf.Lerp(.38f,1,tide),dt);
            if (poolAnchor)
            {
                Vector3 p = poolAnchor.position;
                p.y = level - .12f;
                Layer(spring,pool,p,DistanceGain(ear,p),.94f + .08f*tide,dt);
            }
            if (sillBed)
            {
                Bounds bed = sillBed.bounds;
                float depth = level - bed.max.y;
                Vector3 p = bed.center;
                p.y = Mathf.Max(level,bed.max.y);
                float wet = Mathf.InverseLerp(0,.25f,depth);
                Layer(shore,shallows,p,wet * (.38f + .62f*speed) * DistanceGain(ear,p),.92f + speed*.16f,dt);
            }

            float density = Mathf.Sqrt(Mathf.Clamp01(count/(float)denseCount));
            if (count == 0) center = reef.transform.position;
            float local = DistanceGain(ear,center);
            float wetness = Mathf.InverseLerp(-.12f,.15f,level-center.y);
            Layer(reef,colony,center,density * local * wetness,.86f + .25f*density,dt);

            // Delay the first ambient reply until the M09 formation chord has finished.
            if (count > previousCount || !formed) callTimer = Mathf.Max(callTimer,2.5f);
            previousCount = count;
            if (formed && count > 0 && local > .05f) callTimer -= dt;
            if (calls && formed && count > 0 && local > .05f && callTimer <= 0 && !call.isPlaying)
            {
                FeedbackRoot.StartVoice(call,calls,center,false);
                call.volume = 0;
                callTimer = Mathf.Lerp(12,5,density);
            }
            if (call.isPlaying && calls)
            {
                call.transform.position = center;
                float gain = density * local * Mathf.Lerp(.45f,1,wetness);
                call.volume = Mathf.MoveTowards(call.volume,calls.volume * gain,dt*2);
                if (call.volume == 0) call.Stop();
            }
        }

        void LateUpdate()
        {
            if (Time.time - lastTick > .25f && (spring.isPlaying || shore.isPlaying || reef.isPlaying || call.isPlaying))
                Silence();
        }

        public void Silence()
        {
            if (!spring) return;
            spring.Stop();
            shore.Stop();
            reef.Stop();
            call.Stop();
            previousCount = 0;
            callTimer = 2.5f;
            root.SetWater(0);
            root.SetAmbience(1,1);
        }
        void OnDisable() => Silence();
    }
}
