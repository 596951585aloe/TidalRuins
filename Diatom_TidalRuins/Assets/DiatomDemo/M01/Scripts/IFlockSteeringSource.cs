using UnityEngine;

namespace DiatomDemo.M01
{
    public interface IFlockSteeringSource
    {
        Vector3 SampleSteering(Vector3 position);
    }
}
