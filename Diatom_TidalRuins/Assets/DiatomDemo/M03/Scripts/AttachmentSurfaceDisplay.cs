using TMPro;
using UnityEngine;

namespace DiatomDemo.M03
{
    [DisallowMultipleComponent]
    public sealed class AttachmentSurfaceDisplay : MonoBehaviour
    {
        [SerializeField] private string caption = "Attachable Surface";
        [SerializeField] private TMP_Text capacityLabel;
        [SerializeField] private LineRenderer[] rangeLines;
        [SerializeField] private ParticleSystem markers;
        [SerializeField, Range(6, 60)] private int referencePoints = 30;
        [SerializeField, Range(5, 30)] private int markerUpdatesPerSecond = 12;
        [SerializeField] private Color freeColor = new(0.38f, 0.96f, 0.90f, 0.80f);
        [SerializeField] private Color occupiedColor = new(1f, 0.74f, 0.33f, 1f);

        private static readonly int[] BoxPath = { 0, 1, 3, 2, 0, 4, 5, 7, 6, 4, 5, 1, 3, 7, 6, 2 };
        private readonly ParticleSystem.Particle[] points = new ParticleSystem.Particle[128];
        private AttachableSurface surface;
        private ParticleSystemRenderer markerRenderer;
        private Camera view;
        private float refreshAt;
        private int lastOccupied = -1;
        private int lastCapacity = -1;
        private bool wasVisible;

        private void Awake()
        {
            surface = GetComponent<AttachableSurface>();
            view = Camera.main;
            if (markers == null || capacityLabel == null || rangeLines == null || rangeLines.Length < 3)
            {
                enabled = false;
                return;
            }
            markerRenderer = markers.GetComponent<ParticleSystemRenderer>();
            var main = markers.main;
            main.maxParticles = points.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = markers.emission;
            emission.enabled = false;
            markers.Play(true);
            markers.Pause(true);
        }

        private void LateUpdate()
        {
            bool visible = surface != null && surface.isActiveAndEnabled && surface.ShowDebug && surface.ColliderAvailable;
            if (visible != wasVisible)
            {
                SetVisible(visible);
                if (visible)
                    refreshAt = 0f;
            }

            wasVisible = visible;
            if (!visible)
                return;

            if (view != null)
            {
                Vector3 toward = capacityLabel.transform.position - view.transform.position;
                if (toward.sqrMagnitude > 0.001f)
                    capacityLabel.transform.rotation = Quaternion.LookRotation(toward, Vector3.up);
            }

            if (lastOccupied != surface.OccupiedCount || lastCapacity != surface.Capacity)
            {
                lastOccupied = surface.OccupiedCount;
                lastCapacity = surface.Capacity;
                capacityLabel.text = $"{caption}\n{lastOccupied} / {lastCapacity}";
                refreshAt = 0f;
            }

            DrawRange();
            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + 1f / markerUpdatesPerSecond;
                DrawMarkers();
            }
        }

        private void OnDisable()
        {
            wasVisible = false;
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (capacityLabel != null)
                capacityLabel.enabled = visible;
            if (markerRenderer != null)
                markerRenderer.enabled = visible;
            if (rangeLines == null)
                return;
            foreach (LineRenderer line in rangeLines)
            {
                if (line != null)
                    line.enabled = visible;
            }
        }

        private void DrawMarkers()
        {
            int count = 0;
            for (int i = 0; i < surface.OccupiedCount && count < points.Length; i++)
                AddMarker(surface.OccupiedPoint(i), true, ref count);
            for (int i = 0; !(surface.SurfaceCollider is MeshCollider) && i < referencePoints && count < points.Length; i++)
            {
                SurfaceContact point = surface.DebugSample(i, referencePoints);
                if (surface.HasSpace(point))
                    AddMarker(point, false, ref count);
            }
            markers.SetParticles(points, count);
        }

        private void AddMarker(SurfaceContact contact, bool occupied, ref int count)
        {
            surface.WorldPose(contact, out Vector3 point, out Vector3 normal, out _);
            float gap = occupied ? surface.Offset + 0.024f : 0.009f;
            points[count++] = new ParticleSystem.Particle
            {
                position = point + normal * gap,
                startSize = occupied ? 0.027f : 0.015f,
                startColor = occupied ? occupiedColor : freeColor,
                startLifetime = 1f,
                remainingLifetime = 1f,
                randomSeed = (uint)count
            };
        }

        private void DrawRange()
        {
            if (surface.SurfaceCollider is BoxCollider box)
            {
                rangeLines[1].enabled = rangeLines[2].enabled = false;
                LineRenderer wire = rangeLines[0];
                wire.loop = false;
                wire.positionCount = BoxPath.Length;
                Transform frame = box.transform;
                Vector3 scale = AttachableSurface.AbsoluteScale(frame);
                float range = surface.DetectionDistance;
                Vector3 extent = box.size * 0.5f + new Vector3(range / Mathf.Max(0.0001f, scale.x),
                    range / Mathf.Max(0.0001f, scale.y), range / Mathf.Max(0.0001f, scale.z));
                for (int i = 0; i < BoxPath.Length; i++)
                {
                    int corner = BoxPath[i];
                    Vector3 local = new((corner & 1) == 0 ? -extent.x : extent.x,
                        (corner & 2) == 0 ? -extent.y : extent.y, (corner & 4) == 0 ? -extent.z : extent.z);
                    wire.SetPosition(i, frame.TransformPoint(box.center + local));
                }
                return;
            }

            if (!(surface.SurfaceCollider is SphereCollider sphere)) return;
            Vector3 center = sphere.transform.TransformPoint(sphere.center);
            float radius = AttachableSurface.WorldSphereRadius(sphere) + surface.DetectionDistance;
            const int steps = 34;
            for (int axis = 0; axis < rangeLines.Length; axis++)
            {
                LineRenderer ring = rangeLines[axis];
                ring.loop = true;
                ring.positionCount = steps;
                for (int i = 0; i < steps; i++)
                {
                    float angle = Mathf.PI * 2f * i / steps;
                    float x = Mathf.Cos(angle) * radius;
                    float y = Mathf.Sin(angle) * radius;
                    Vector3 offset = axis switch
                    {
                        0 => new Vector3(x, y, 0f),
                        1 => new Vector3(x, 0f, y),
                        _ => new Vector3(0f, x, y)
                    };
                    ring.SetPosition(i, center + offset);
                }
            }
        }
    }
}
