using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using DiatomDemo.M02;
using DiatomDemo.TidalMVP;

namespace DiatomDemo.Feedback.Editor
{
    public static class FeedbackInstaller
    {
        const string Dir = "Assets/DiatomDemo/Feedback/";
        const string Prefab = Dir + "FeedbackRoot.prefab";
        static FeedbackProfile Create(string name, string bus, float volume, float amplitude, params string[] paths)
        {
            var path = Dir + name + ".asset";
            var p = AssetDatabase.LoadAssetAtPath<FeedbackProfile>(path);
            if (p) return p;
            p = ScriptableObject.CreateInstance<FeedbackProfile>();
            p.group = AssetDatabase.LoadAssetAtPath<AudioMixer>(Dir+"DiatomAudio.mixer").FindMatchingGroups(bus).Single();
            p.clips = paths.Select(x=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/DiatomDemo/"+x)).ToArray();
            if (p.clips.Any(x=>!x)) throw new System.Exception("Missing clip: "+name);
            p.volume = volume;
            p.amplitude = amplitude;
            if (bus != "Interaction" && name != "Splash") p.spatialBlend = p.pitchVariation = 0;
            if (name == "PoolAir" || name == "ShallowWater" || name == "ColonyAir" || name == "ColonyCalls")
                p.spatialBlend = 1;
            if (name == "Attachment") p.cooldown = .5f;
            if (name == "Drag") { p.spatialBlend = 1; p.cooldown = .26f; p.duration = .025f; p.priority = 0; }
            if (name == "Turn") { p.duration = .025f; p.priority = 0; }
            if (name == "Bridge" || name == "Colony") { p.spatialBlend = .65f; p.pitchVariation = 0; }
            if (name == "Denied") { p.priority = 3; p.pulses = 2; p.duration = .035f; }
            AssetDatabase.CreateAsset(p,path);
            return p;
        }

        static GameObject Build()
        {
            var go = new GameObject("FeedbackRoot");
            try
            {
                var r = go.AddComponent<FeedbackRoot>();
                r.ambience = Create("Ambience","Ambience",.18f,0,"Sounds/freesound_community-underwater-loop-amb-6182.mp3");
                r.water = Create("Bubbles","Water",.25f,0,"Sounds/loop_bubbles_02.ogg");
                r.ui = Create("Confirm","UI",.45f,.3f,"Feedback/Clips/880.wav");
                r.warning = Create("Denied","UI",.45f,.25f,"Feedback/Clips/440.wav");
                r.interaction = Create("Splash","Water",.55f,0,"Feedback/Clips/splash_09.ogg","Feedback/Clips/splash_10.ogg","Feedback/Clips/splash_15.ogg");
                Create("Chirp","Interaction",.35f,0,"Feedback/Clips/cute-creature-chirp-01.mp3");
                return PrefabUtility.SaveAsPrefabAsset(go,Prefab);
            }
            finally { Object.DestroyImmediate(go); }
        }

        public static void InstallM09(TidalMvpExperience exp, FeedbackRoot root)
        {
            var cues = exp.GetComponent<TidalFeedbackBinder>();
            if (!cues) cues = exp.gameObject.AddComponent<TidalFeedbackBinder>();
            cues.root = root;
            if (!cues.drag) cues.drag = Create("Drag","Water",.21f,.12f,
                "Feedback/Clips/splash_09.ogg","Feedback/Clips/splash_10.ogg","Feedback/Clips/splash_15.ogg");
            if (!cues.turn) cues.turn = Create("Turn","Interaction",.33f,.16f,"Feedback/Clips/Turn.wav");
            if (!cues.attached) cues.attached = Create("Attachment","Interaction",.26f,0,"Feedback/Clips/cute-creature-chirp-01.mp3");
            if (!cues.colony) cues.colony = Create("Colony","Interaction",.48f,0,"Feedback/Clips/Colony.wav");
            if (!cues.bridge) cues.bridge = Create("Bridge","UI",.48f,0,"Feedback/Clips/Bridge.wav");
            exp.cues = cues;
            EditorUtility.SetDirty(cues);
            EditorUtility.SetDirty(exp);
        }

        public static void InstallM10(TidalMvpExperience exp, FeedbackRoot root)
        {
            var scene = exp.transform.root;
            var zones = root.GetComponent<TidalSoundscape>();
            if (!zones) zones = root.gameObject.AddComponent<TidalSoundscape>();
            zones.poolAnchor = scene.Find("03_Objectives/SourceMarker");
            zones.sillBed = scene.Find("02_Basin/ShallowSill/Bed").GetComponent<Collider>();
            if (!zones.poolAnchor || !zones.sillBed) throw new System.Exception("Missing basin anchors");
            if (!zones.pool) zones.pool = Create("PoolAir","Ambience",.22f,0,"Sounds/loop_bubbles_02.ogg");
            if (!zones.shallows) zones.shallows = Create("ShallowWater","Water",.26f,0,"Feedback/Clips/loop_water_02.ogg");
            if (!zones.colony) zones.colony = Create("ColonyAir","Interaction",.24f,0,"Feedback/Clips/loop_bubbles_1.ogg");
            if (!zones.calls) zones.calls = Create("ColonyCalls","Interaction",.19f,0,
                "Feedback/Clips/cute-creature-chirp-01.mp3","Feedback/Clips/cute-creature-chirp-02.mp3");
            if (!exp.soundscape) root.water = Create("TidalFlow","Water",.32f,0,"Feedback/Clips/loop_water_01.ogg");
            exp.soundscape = zones;
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            EditorUtility.SetDirty(zones);
            EditorUtility.SetDirty(exp);
        }

        public static void Install(Transform runtime)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (!prefab) prefab = Build();
            var root = runtime.GetComponentInChildren<FeedbackRoot>(true);
            if (!root) root = ((GameObject)PrefabUtility.InstantiatePrefab(prefab,runtime)).GetComponent<FeedbackRoot>();
            var h = root.GetComponent<HapticManager>();
            var players = runtime.GetComponentsInChildren<HapticImpulsePlayer>(true);
            h.left = players.Single(x=>x.name=="Left Controller");
            h.right = players.Single(x=>x.name=="Right Controller");
            PrefabUtility.RecordPrefabInstancePropertyModifications(h);
            var exp = runtime.GetComponentInChildren<TidalMvpExperience>(true);
            exp.feedback = root;
            InstallM09(exp,root);
            InstallM10(exp,root);
            EditorUtility.SetDirty(exp);
            foreach (var button in runtime.GetComponentsInChildren<SpatialFieldSwitch>(true))
            {
                var emitter = button.GetComponent<FeedbackEmitter>();
                if (!emitter) emitter = button.gameObject.AddComponent<FeedbackEmitter>();
                emitter.root = root;
                emitter.profile = root.interaction;
                emitter.onSelect = button.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
                EditorUtility.SetDirty(emitter);
            }
        }
    }
}
