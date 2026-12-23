using UnityEngine;
using UnityEngine.Audio;

namespace DiatomDemo.Feedback
{
    public enum FeedbackHand { None, Left, Right, Both }

    [CreateAssetMenu(menuName = "Diatom/Feedback Profile")]
    public sealed class FeedbackProfile : ScriptableObject
    {
        public AudioMixerGroup group;
        public AudioClip[] clips;
        [Range(0,1)] public float volume = .45f;
        [Range(0,1)] public float spatialBlend = 1;
        [Range(0,.3f)] public float pitchVariation = .06f;
        [Min(0)] public float cooldown = .12f;
        [Range(0,1)] public float amplitude;
        [Range(.01f,.5f)] public float duration = .06f;
        [Range(1,8)] public int pulses = 1;
        [Min(.01f)] public float gap = .035f;
        [Range(0,5)] public int priority = 1;
    }
}
