#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace DiatomDemo.Feedback.Editor
{
    // Play Mode only. Isolated XRI output for testing without a headset.
    public sealed class HapticProbe : MonoBehaviour, IXRHapticImpulseProvider,
        IXRHapticImpulseChannelGroup, IXRHapticImpulseChannel
    {
        public int count;
        public float amplitude, duration;
        public int channelCount => 1;
        public IXRHapticImpulseChannelGroup GetChannelGroup() => this;
        public IXRHapticImpulseChannel GetChannel(int channel = 0) => this;
        public bool SendHapticImpulse(float amplitude, float duration, float frequency = 0)
        {
            count++;
            this.amplitude = amplitude;
            this.duration = duration;
            return true;
        }

        static HapticImpulsePlayer Player(Transform parent, string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent);
            var probe = go.AddComponent<HapticProbe>();
            var player = go.AddComponent<HapticImpulsePlayer>();
            player.hapticOutput.SetObjectReference(probe);
            player.hapticOutput.inputSourceMode = XRInputHapticImpulseProvider.InputSourceMode.ObjectReference;
            return player;
        }

        public static void Run()
        {
            if (!Application.isPlaying) return;
            var root = FindAnyObjectByType<FeedbackRoot>();
            var h = new GameObject("Haptic Test").AddComponent<HapticManager>();
            h.left = Player(h.transform,"Left");
            h.right = Player(h.transform,"Right");
            h.strength = .5f;
            h.Play(root.warning, FeedbackHand.Left);
            h.Play(root.ui, FeedbackHand.Left);
            h.Play(root.ui, FeedbackHand.Right);
        }
    }
}

#endif
