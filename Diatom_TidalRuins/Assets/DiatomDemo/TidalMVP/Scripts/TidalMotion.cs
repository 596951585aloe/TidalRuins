using UnityEngine;

namespace DiatomDemo.TidalMVP
{
    // Reversing direction keeps the current phase, including at zone boundaries.
    internal sealed class TidalMotion
    {
        readonly CanvasGroup group;
        float phase;
        public bool Hidden => phase <= 0;
        public bool Ready => phase >= 1;
        public float Scale { get; private set; } = 1;

        public TidalMotion(RectTransform rect)
        {
            group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.interactable = group.blocksRaycasts = false;
        }

        public void Step(bool show, bool buttons, TidalHintLayout settings, float dt)
        {
            float seconds = show ? settings.enterSeconds : settings.exitSeconds;
            phase = Mathf.MoveTowards(phase,show ? 1 : 0,seconds > 0 ? dt / seconds : 1);
            float ease = phase * phase * (3 - 2 * phase);
            group.alpha = ease;
            Scale = 1 - settings.scaleTravel * (1 - ease);
            group.interactable = group.blocksRaycasts = buttons && show && Ready;
        }
    }
}
