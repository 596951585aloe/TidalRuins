using TMPro;
using UnityEngine;

namespace DiatomDemo.L01
{
    public sealed class LevelDebug : MonoBehaviour
    {
        [SerializeField] private TMP_Text[] labels;
        [SerializeField] private bool visible;

        private void Awake() => Apply();
        public void Toggle()
        {
            visible = !visible;
            Apply();
        }

        private void Apply()
        {
            foreach (TMP_Text label in labels)
                label.enabled = visible;
        }
    }
}
