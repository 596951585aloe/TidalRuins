using UnityEngine;

namespace Diatom.MaterialLab
{
    public sealed class SpecimenMotion : MonoBehaviour
    {
        [Range(0, 80)] public float amplitude = 34;
        [Range(4, 60)] public float period = 19;
        Quaternion initial;

        void Awake() => initial = transform.localRotation;

        void Update()
        {
            float t = 2 * Mathf.PI * Time.time / period;
            transform.localRotation = initial * Quaternion.Euler(amplitude * Mathf.Sin(t), 0, 6 * Mathf.Sin(2 * t));
        }
    }
}
