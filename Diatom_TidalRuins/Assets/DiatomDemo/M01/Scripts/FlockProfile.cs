using System;
using UnityEngine;

namespace DiatomDemo.M01
{
    public enum FlockRule { Wander, Separation, Alignment, Cohesion, ObstacleAvoidance, Boundary }

    [Serializable]
    public struct SteeringRule
    {
        public bool enabled;
        [Min(0f)] public float weight;
        [Min(0.01f)] public float radius;

        public SteeringRule(bool enabled, float weight, float radius)
        {
            this.enabled = enabled;
            this.weight = weight;
            this.radius = radius;
        }

        public bool IsActive => enabled && weight > 0f && radius > 0f;
    }

    [CreateAssetMenu(menuName = "Diatom/M01/Flock Profile", fileName = "Flock Profile")]
    public sealed class FlockProfile : ScriptableObject
    {
        [Header("Steering")]
        [Tooltip("Radius of the moving wander target around the direction of travel, in metres.")]
        public SteeringRule wander = new(true, 0.95f, 0.25f);
        public SteeringRule separation = new(true, 2.15f, 0.17f);
        public SteeringRule alignment = new(true, 0.9f, 0.34f);
        public SteeringRule cohesion = new(true, 0.52f, 0.38f);
        [Tooltip("Forward obstacle look-ahead distance, in metres.")]
        public SteeringRule obstacleAvoidance = new(true, 2.7f, 0.33f);
        [Tooltip("Distance from a wall at which steering starts, in metres.")]
        public SteeringRule boundary = new(true, 2.5f, 0.28f);

        [Header("Motion")]
        [Min(0.01f)] public float cruiseSpeed = 0.40f;
        [Min(0f)] public float minimumSpeed = 0.12f;
        [Min(0.01f)] public float maximumSpeed = 0.75f;
        [Min(0.01f)] public float maximumAcceleration = 2.8f;
        [Min(1f)] public float turnDegreesPerSecond = 180f;
        [Min(0f)] public float speedRecovery = 2.2f;
        [Min(0f)] public float wanderFrequency = 1.15f;
        [Min(0f)] public float swayFrequency = 2.9f;
        [Range(0f, 0.35f)] public float swayAmount = 0.12f;

        public SteeringRule GetRule(FlockRule rule)
        {
            return rule switch
            {
                FlockRule.Wander => wander,
                FlockRule.Separation => separation,
                FlockRule.Alignment => alignment,
                FlockRule.Cohesion => cohesion,
                FlockRule.ObstacleAvoidance => obstacleAvoidance,
                FlockRule.Boundary => boundary,
                _ => default
            };
        }

        public void SetRule(FlockRule rule, SteeringRule value)
        {
            switch (rule)
            {
                case FlockRule.Wander: wander = value; break;
                case FlockRule.Separation: separation = value; break;
                case FlockRule.Alignment: alignment = value; break;
                case FlockRule.Cohesion: cohesion = value; break;
                case FlockRule.ObstacleAvoidance: obstacleAvoidance = value; break;
                case FlockRule.Boundary: boundary = value; break;
            }
        }
    }
}
