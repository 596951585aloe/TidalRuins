using UnityEngine;

namespace DiatomDemo.L01
{
    [DisallowMultipleComponent]
    public sealed class PositionDoor : MonoBehaviour
    {
        [SerializeField] private Transform panel;
        [SerializeField] private Vector3 travel = Vector3.up * 2.65f;
        [SerializeField, Min(0.05f)] private float seconds = 1.2f;
        private Vector3 closed;
        private float progress;

        public bool IsOpen { get; private set; }
        public bool FullyOpen => IsOpen && progress >= 1f;

        private void Awake() => closed = panel.localPosition;
        public void Open() => IsOpen = true;
        public void Close() => IsOpen = false;

        private void Update()
        {
            progress = Mathf.MoveTowards(progress, IsOpen ? 1f : 0f, Time.deltaTime / seconds);
            panel.localPosition = closed + travel * Mathf.SmoothStep(0f, 1f, progress);
        }
    }
}
