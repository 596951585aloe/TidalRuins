using UnityEngine;

namespace DiatomDemo.M02
{
    [AddComponentMenu("Diatom/M02/Field Motion Response")]
    [DisallowMultipleComponent]
    public sealed class FieldMotionResponse : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float response = 1.25f;
        [SerializeField, Min(0f)] private float drag = 1.95f;
        [SerializeField, Min(0f)] private float returnSpring = 1.40f;
        [SerializeField, Min(0.01f)] private float maxSpeed = 0.80f;

        private Vector3 restLocal;
        private Vector3 velocity;

        private void OnEnable()
        {
            restLocal = transform.localPosition;
            velocity = Vector3.zero;
        }

        private void Update()
        {
            Vector3 position = transform.position;
            Vector3 rest = transform.parent == null ? restLocal : transform.parent.TransformPoint(restLocal);
            float dt = Time.deltaTime;
            Vector3 acceleration = SpatialInfluenceField.SampleAll(position).Vector * response
                + (rest - position) * returnSpring;
            velocity = Vector3.ClampMagnitude((velocity + acceleration * dt) * Mathf.Exp(-drag * dt), maxSpeed);
            transform.position = position + velocity * dt;
        }
    }
}
