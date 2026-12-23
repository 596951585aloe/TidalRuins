using DiatomDemo.M03;
using UnityEngine;

namespace DiatomDemo.Feedback
{
    [DisallowMultipleComponent]
    public sealed class TidalFeedbackBinder : MonoBehaviour
    {
        public FeedbackRoot root;
        public FeedbackProfile drag, turn, attached, colony, bridge;
        [Min(.01f)] public float dragMetres = .09f;
        [Min(1)] public float turnDegrees = 15;
        [Min(1)] public int colonySize = 5;
        [Min(1)] public int stableSamples = 3;

        bool dry, formed;
        public bool Formed => formed;
        int consecutive;
        float nextChirp;
        Vector3 lastContact;
        int generation;

        public void ResetState(bool routeDry)
        {
            dry = routeDry;
            formed = false;
            consecutive = 0;
            nextChirp = 0;
            lastContact = transform.position;
            generation++;
        }

        public void Contact(AttachmentChange change)
        {
            if (!isActiveAndEnabled || !root || !change.Surface) return;
            change.Surface.WorldPose(change.Contact, out lastContact, out _, out _);
            if (!attached || Time.unscaledTime < nextChirp) return;
            nextChirp = Time.unscaledTime + attached.cooldown;
            root.Play(attached,lastContact);
        }

        public void SampleColony(int count, Transform target)
        {
            if (!isActiveAndEnabled || !root || formed) return;
            consecutive = count >= colonySize ? consecutive + 1 : 0;
            if (consecutive < stableSamples) return;
            formed = true;
            root.Play(colony,target ? target.position : lastContact);
        }

        public void Access(bool nowDry, Transform landing)
        {
            bool opened = !dry && nowDry;
            dry = nowDry;
            if (opened && isActiveAndEnabled && root && landing)
                root.Play(bridge,landing.position);
        }

        // Owned by a single buoy. Only integrate movement produced inside the input tick.
        public struct Motion
        {
            int epoch;
            Vector3 delta;
            float yaw, nextMove, nextTurn;
            FeedbackHand owner;

            public void Step(TidalFeedbackBinder b, Vector3 movement, float degrees,
                Vector3 position, FeedbackHand hand)
            {
                if (!b || !b.isActiveAndEnabled || !b.root) return;
                if (epoch != b.generation || owner != hand)
                    this = new Motion { epoch = b.generation, owner = hand };
                movement.y = 0;
                delta += movement;
                yaw += degrees;
                float now = Time.unscaledTime;
                if (b.turn && Mathf.Abs(degrees) > .001f && Mathf.Abs(yaw) >= b.turnDegrees && now >= nextTurn)
                {
                    yaw = 0;
                    nextTurn = now + b.turn.cooldown;
                    b.root.Play(b.turn,position,hand);
                }
                if (b.drag && movement.sqrMagnitude > 1e-9f &&
                    delta.sqrMagnitude >= b.dragMetres * b.dragMetres && now >= nextMove)
                {
                    delta = Vector3.zero;
                    nextMove = now + b.drag.cooldown;
                    b.root.Play(b.drag,position,hand);
                }
            }
        }
    }
}
