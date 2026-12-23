using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace DiatomDemo.Feedback
{
    public sealed class HapticManager : MonoBehaviour
    {
        public HapticImpulsePlayer left, right;
        public bool vibrations = true;
        [Range(0,1)] public float strength = 1;
        readonly Coroutine[] jobs = new Coroutine[2];
        readonly int[] priorities = new int[2];

        public FeedbackHand Resolve(Transform source)
        {
            if (!source) return FeedbackHand.None;
            if (left && source.IsChildOf(left.transform)) return FeedbackHand.Left;
            if (right && source.IsChildOf(right.transform)) return FeedbackHand.Right;
            return FeedbackHand.None;
        }

        public void Play(FeedbackProfile p, FeedbackHand hand)
        {
            if (!p || p.amplitude <= 0 || hand == FeedbackHand.None) return;
            if (hand == FeedbackHand.Left || hand == FeedbackHand.Both) Schedule(left,0,p);
            if (hand == FeedbackHand.Right || hand == FeedbackHand.Both) Schedule(right,1,p);
        }

        bool Ready(HapticImpulsePlayer player) => isActiveAndEnabled && vibrations &&
            strength > 0 && Application.isFocused && player && player.isActiveAndEnabled;

        void Schedule(HapticImpulsePlayer player, int index, FeedbackProfile p)
        {
            if (!Ready(player)) return;
            if (jobs[index] != null)
            {
                if (p.priority <= priorities[index]) return;
                StopCoroutine(jobs[index]);
            }
            priorities[index] = p.priority;
            jobs[index] = StartCoroutine(Run(player,index,p));
        }

        IEnumerator Run(HapticImpulsePlayer player, int index, FeedbackProfile p)
        {
            for (int i=0; i<p.pulses; i++)
            {
                if (!Ready(player) || !player.SendHapticImpulse(p.amplitude * strength, p.duration))
                {
                    yield return null;
                    break;
                }
                yield return new WaitForSecondsRealtime(p.duration + p.gap);
            }
            jobs[index] = null;
        }

        public void Cancel()
        {
            StopAllCoroutines();
            jobs[0] = jobs[1] = null;
        }
        void OnDisable() => Cancel();
        void OnApplicationFocus(bool focused) { if (!focused) Cancel(); }
    }
}
