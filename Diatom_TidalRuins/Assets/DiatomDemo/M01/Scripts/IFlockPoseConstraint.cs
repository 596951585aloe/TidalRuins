using UnityEngine;

namespace DiatomDemo.M01
{
    public interface IFlockPoseConstraint
    {
        void ResetAgents(int count, int seed);
        bool UpdateExisting(int index, float step, ref Vector3 position, ref Vector3 velocity);
        bool TryConstrain(int index, float step, ref Vector3 position, ref Vector3 velocity);
        bool TryGetAnchor(int index, out Vector3 position);
    }

    public interface IFlockGroupPresentation
    {
        void Bind(Transform[] agents, int count);
        void Present(int index, Transform agent, float deltaTime);
    }
}
