using DiatomDemo.M01;
using UnityEngine;

namespace DiatomDemo.L01
{
    public sealed class PuzzleRoomReset : MonoBehaviour
    {
        [SerializeField] private FlockGroup[] flocks;
        [SerializeField] private LevelTool[] tools;
        [SerializeField] private ColonySensor sensor;

        public void ResetRoom()
        {
            foreach (LevelTool tool in tools)
                tool.ReturnHome();
            foreach (FlockGroup flock in flocks)
                flock.ResetSwarm();
            sensor.ResetSensor();
        }
    }
}
