using System;
using Diatom.Tides;
using DiatomDemo.M02;
using UnityEngine;

namespace DiatomDemo.TidalMVP
{
    // Visual adapter only. TidePool owns the surface; M02 owns all gameplay forces.
    [Serializable]
    internal sealed class TidalWaterFeedback
    {
        public bool enabled = true;
        [Range(0, 2)] public float rippleStrength = 1f;
        [Range(0, 2)] public float flowStrength = 1f;
        [Range(0, 1)] public float foamStrength = .58f;
        [Range(0, 1)] public float trailFoam = .48f;
        [Range(.05f, .4f)] public float trailSpacing = .13f;
        [Range(.1f, 1.5f)] public float fadeSeconds = .48f;

        // Separate budgets. A fast drag may skip a sample, never evict a visible crest.
        // Keep MaxRings in sync with Tidal.shader.
        const int MaxFields = 3, MaxTrails = 6, MaxSwitches = 3, MaxRings = MaxTrails + MaxSwitches;
        const float TrailLife = .66f, SwitchLife = 1.4f;
        static readonly int Area = Shader.PropertyToID("_M07Area");
        static readonly int Settings = Shader.PropertyToID("_M07Params");
        static readonly int Fields = Shader.PropertyToID("_M07Fields");
        static readonly int Motion = Shader.PropertyToID("_M07Motion");
        static readonly int Rings = Shader.PropertyToID("_M07Rings");
        static readonly int Wake = Shader.PropertyToID("_M07Wake");

        struct State
        {
            public bool ready, on;
            public Vector2 position, lastTrail;
            public float alpha, time, power, travel;
        }

        readonly State[] states = new State[MaxFields];
        readonly Vector4[] sources = new Vector4[MaxFields], motion = new Vector4[MaxFields];
        readonly Vector4[] rings = new Vector4[MaxRings], wake = new Vector4[MaxRings];
        MaterialPropertyBlock block;
        Renderer water;
        int count, trails;
        bool published;

        public void Clear()
        {
            Array.Clear(states, 0, states.Length);
            count = trails = 0;
            if (published && water)
            {
                water.GetPropertyBlock(block);
                block.SetVector(Settings, Vector4.zero);
                water.SetPropertyBlock(block);
            }
            published = false;
        }

        bool Pulse(Vector2 p, float amplitude, Vector2 direction, float length = 0f)
        {
            bool trail = length > 0;
            if (trail ? trails >= MaxTrails : count - trails >= MaxSwitches) return false;
            rings[count] = new Vector4(p.x, p.y, Time.time, amplitude);
            wake[count++] = new Vector4(direction.x, direction.y, length, trailFoam);
            if (trail) trails++;
            return true;
        }

        public void Draw(TidePool pool, SpatialInfluenceField[] fields)
        {
            if (!enabled || !pool || !pool.isActiveAndEnabled || !pool.surface)
            {
                Clear();
                return;
            }
            if (!water || water.transform != pool.surface)
            {
                Clear();
                water = pool.surface.GetComponent<Renderer>();
                if (!water) return;
            }

            int keep = 0;
            trails = 0;
            for (int i = 0; i < count; i++)
            {
                bool trail = wake[i].z > 0;
                if (Time.time - rings[i].z >= (trail ? TrailLife : SwitchLife)) continue;
                if (trail) trails++;
                rings[keep] = rings[i];
                wake[keep++] = wake[i];
            }
            count = keep;
            int active = 0;
            for (int i = 0; i < Mathf.Min(fields.Length, MaxFields); i++)
            {
                var field = fields[i];
                ref State state = ref states[i];
                if (!field || !field.isActiveAndEnabled) { state = default; continue; }
                Vector3 center = field.transform.position;
                Vector2 p = new(center.x, center.z);
                bool on = field.FieldEnabled;
                if (!state.ready)
                    state = new State { ready = true, position = p, lastTrail = p, time = Time.time };
                if (on != state.on)
                    Pulse(p, on ? 1f : .52f, Vector2.zero);
                state.on = on;

                Vector2 delta = p - state.lastTrail;
                float distance = delta.magnitude;
                if (distance >= trailSpacing && Time.time - state.time >= TrailLife / MaxTrails)
                {
                    float speed = (p - state.position).magnitude / Mathf.Max(.001f, Time.deltaTime);
                    // Connect successive samples, including when a frame spans more than one spacing.
                    if (distance > 1.8f || Pulse(p, Mathf.Clamp(.2f + speed * .22f, .2f, .9f),
                            delta / distance, distance))
                    {
                        state.time = Time.time;
                        state.lastTrail = p;
                    }
                }
                state.position = p;
                state.alpha = Mathf.MoveTowards(state.alpha, on ? 1f : 0f, Time.deltaTime / (on ? .22f : fadeSeconds));
                if (state.alpha <= 0) continue;

                float r = field.Radius;
                float dy = pool.Level - center.y;
                float footprint = Mathf.Sqrt(Mathf.Max(0f, r * r - dy * dy));
                if (footprint < .06f) continue;
                if (on) state.power = Mathf.Clamp(field.Sample(center + Vector3.right * (.2f * r)).Strength / 1.55f, 0f, 1.5f);
                Vector3 axis = field.Axis;
                Vector2 dir = new(axis.x, axis.z);
                float radial = field.Kind == FieldKind.Attraction ? -1f : field.Kind == FieldKind.Repulsion ? 1f : 0f;
                if (radial == 0 && (field.Kind != FieldKind.Current || dir.sqrMagnitude < .0001f)) continue;
                dir.Normalize();
                sources[active] = new Vector4(p.x, p.y, footprint, state.alpha * state.power * footprint / r);
                // Integrate phase so depth and fade changes cannot jump the wave backwards.
                state.travel += Time.deltaTime * (.38f + .22f * state.power);
                motion[active++] = new Vector4(dir.x, dir.y, radial, state.travel + i * .1f);
            }

            if (!published && active == 0 && count == 0) return;
            block ??= new MaterialPropertyBlock();
            water.GetPropertyBlock(block);
            block.SetVector(Settings, new Vector4(active, count, rippleStrength, foamStrength));
            // Cull the rest of the water before entering either per-pixel loop.
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            for (int j = 0; j < active + count; j++)
            {
                int k = j - active;
                Vector4 source = k < 0 ? sources[j] : rings[k];
                float range = k < 0 ? source.z : wake[k].z > 0 ? wake[k].z + .52f : 2.5f;
                Vector2 center = new(source.x, source.y);
                lo = Vector2.Min(lo, center - Vector2.one * range);
                hi = Vector2.Max(hi, center + Vector2.one * range);
            }
            if (active + count > 0) block.SetVector(Area, new Vector4(lo.x, lo.y, hi.x, hi.y));
            if (active > 0)
            {
                for (int j = 0; j < active; j++) sources[j].w *= flowStrength;
                block.SetVectorArray(Fields, sources);
                block.SetVectorArray(Motion, motion);
            }
            if (count > 0)
            {
                block.SetVectorArray(Rings, rings);
                block.SetVectorArray(Wake, wake);
            }
            water.SetPropertyBlock(block);
            published = active > 0 || count > 0;
        }
    }
}
