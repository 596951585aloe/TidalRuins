using DiatomDemo.M01;
using UnityEngine;

namespace DiatomDemo.M02
{
    [AddComponentMenu("Diatom/M02/M01 Field Adapter")]
    [DisallowMultipleComponent]
    public sealed class FieldFlockAdapter : MonoBehaviour, IFlockSteeringSource
    {
        [SerializeField, Min(0f)] private float influence = 0.95f;
        [SerializeField, Min(0f)] private float attractionResponse = 1f;
        [Tooltip("Constant world-space acceleration, for example sinking.")]
        [SerializeField] private Vector3 bias;

        private FlockGroup group;

        private void Awake() => group = GetComponent<FlockGroup>();

        public Vector3 SampleSteering(Vector3 position)
        {
            return SpatialInfluenceField.SampleAll(position, group != null ? group.Species : SpeciesId.Unspecified,
                attractionResponse).Vector * influence + bias;
        }
    }
}
