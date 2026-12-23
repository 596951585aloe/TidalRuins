using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Scripting.APIUpdating;

namespace DiatomDemo.M01
{
    [AddComponentMenu("Diatom/M01/Flock Group")]
    [MovedFrom(true, "DiatomDemo.M01", null, "FlockLab")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FlockMotion))]
    public sealed class FlockGroup : MonoBehaviour
    {
        [FormerlySerializedAs("spherePrefab")]
        [SerializeField] private Transform organismPrefab;
        [SerializeField, Range(1, 200)] private int population = 60;
        [SerializeField] private int seed = 1827;
        [SerializeField] private SpeciesId species;
        [Tooltip("Optional starting area inside the movement volume.")]
        [SerializeField] private Transform spawnCenter;
        [SerializeField] private Vector3 spawnHalfExtents = new Vector3(0.5f, 0.2f, 0.5f);
        [SerializeField] private bool paused;
        [Tooltip("Optional IFlockGroupPresentation for colour and orientation.")]
        [SerializeField] private MonoBehaviour presentation;
        [SerializeField] private FlockSpeedStretch speedStretch = new();

        private readonly Transform[] pool = new Transform[200];
        private readonly Vector3[] spawnPositions = new Vector3[200];
        private FlockMotion motion;
        private int pooledCount;

        public FlockMotion Motion => motion != null ? motion : GetComponent<FlockMotion>();
        public int Population => population;
        public SpeciesId Species => species;
        public bool Paused => paused;

        private void Awake()
        {
            motion = GetComponent<FlockMotion>();
            ResetSwarm();
        }

        private void Update()
        {
            if (motion.Count != population && organismPrefab != null && motion.Environment != null)
                ResetSwarm();

            if (paused || motion.Count == 0)
                return;

            motion.Advance(Time.deltaTime);
        }

        private void LateUpdate()
        {
            IFlockGroupPresentation view = presentation != null && presentation.isActiveAndEnabled
                ? presentation as IFlockGroupPresentation : null;
            if (motion.Count == 0 || (paused && view == null))
                return;

            bool stretch = speedStretch.BeginFrame(pool, motion.Count, species, presentation == null, Time.deltaTime);
            FlockProfile profile = motion.CurrentProfile;
            for (int i = 0; i < motion.Count; i++)
            {
                pool[i].position = motion.RenderPosition(i);
                if (stretch)
                    speedStretch.Apply(pool[i], motion.VelocityAt(i), profile);
                view?.Present(i, pool[i], Time.deltaTime);
            }
        }

        public void SetPopulation(int count)
        {
            count = Mathf.Clamp(count, 1, pool.Length);
            if (population == count && Motion.Count == count)
                return;

            population = count;
            ResetSwarm();
        }

        internal void SetAgentVisible(int index, bool visible)
        {
            if (index >= 0 && index < pooledCount && pool[index])
                pool[index].gameObject.SetActive(visible);
        }

        public void SetPaused(bool value)
        {
            paused = value;
        }

        [ContextMenu("Reset Swarm (Play Mode)")]
        public void ResetSwarm()
        {
            if (!Application.isPlaying || organismPrefab == null || Motion.Environment == null)
                return;

            population = Mathf.Clamp(population, 1, pool.Length);
            while (pooledCount < population)
            {
                Transform sphere = Instantiate(organismPrefab, transform);
                sphere.name = $"Organism {pooledCount + 1:000}";
                pool[pooledCount++] = sphere;
            }

            var random = new System.Random(seed);
            for (int i = 0; i < pooledCount; i++)
            {
                bool active = i < population;
                pool[i].gameObject.SetActive(active);
                if (!active)
                    continue;

                spawnPositions[i] = Motion.Environment.SpawnPoint(random, spawnCenter, spawnHalfExtents);
                pool[i].position = spawnPositions[i];
            }
            Motion.ResetMotion(spawnPositions, population, seed);
            speedStretch.Reset(pool, population, organismPrefab, species, presentation == null);
            if (presentation is IFlockGroupPresentation view)
                view.Bind(pool, population);
        }
    }
}
