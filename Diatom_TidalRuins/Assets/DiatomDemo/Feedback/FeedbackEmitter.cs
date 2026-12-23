using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DiatomDemo.Feedback
{
    public sealed class FeedbackEmitter : MonoBehaviour
    {
        public FeedbackRoot root;
        public FeedbackProfile profile;
        public XRBaseInteractable onSelect;
        float next;
        void OnEnable()
        {
            next = 0;
            if (onSelect) onSelect.selectEntered.AddListener(Selected);
        }
        void OnDisable()
        {
            if (onSelect) onSelect.selectEntered.RemoveListener(Selected);
        }
        void Selected(SelectEnterEventArgs args)
        {
            if (root && root.Haptics) Trigger(root.Haptics.Resolve(args.interactorObject.transform));
        }
        public void Emit() => Trigger(FeedbackHand.None);
        public void Trigger(FeedbackHand hand)
        {
            if (!isActiveAndEnabled || !root || !profile || Time.unscaledTime < next) return;
            next = Time.unscaledTime + profile.cooldown;
            root.Play(profile,transform.position, hand);
        }
    }
}
