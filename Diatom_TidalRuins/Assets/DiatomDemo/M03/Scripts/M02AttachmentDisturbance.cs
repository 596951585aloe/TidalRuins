using DiatomDemo.M01;
using DiatomDemo.M02;
using UnityEngine;

namespace DiatomDemo.M03
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Diatom/M03/M02 Disturbance Adapter")]
    public sealed class M02AttachmentDisturbance : MonoBehaviour, IAttachmentDisturbance
    {
        [SerializeField, Min(0f)] private float response = 1f;

        private FlockGroup group;

        private void Awake() => group = GetComponent<FlockGroup>();

        public float SampleForce(Vector3 position)
        {
            return SpatialInfluenceField.SampleAll(position, group != null ? group.Species : SpeciesId.Unspecified).Vector.magnitude * response;
        }
    }
}
