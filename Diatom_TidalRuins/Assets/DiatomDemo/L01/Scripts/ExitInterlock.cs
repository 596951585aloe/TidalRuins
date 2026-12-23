using UnityEngine;

namespace DiatomDemo.L01
{
    public sealed class ExitInterlock : MonoBehaviour
    {
        [SerializeField] private ColonySensor[] locks;
        [SerializeField] private PositionDoor exit;
        [SerializeField] private GameObject arrivalSignal;

        public bool Arrived { get; private set; }

        private void Update()
        {
            if (exit.IsOpen || locks.Length == 0)
                return;

            foreach (ColonySensor item in locks)
            {
                if (!item.Activated)
                    return;
            }
            exit.Open();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Arrived || !exit.FullyOpen || other.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() == null)
                return;

            Arrived = true;
            if (arrivalSignal != null)
                arrivalSignal.SetActive(true);
        }
    }
}
