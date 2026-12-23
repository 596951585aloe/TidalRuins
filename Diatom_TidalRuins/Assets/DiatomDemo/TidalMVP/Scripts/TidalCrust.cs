using System.Collections.Generic;
using DiatomDemo.M01;
using UnityEngine;

namespace DiatomDemo.TidalMVP
{
    // One runtime material for the slide and one combined mesh for the sediment.
    internal sealed class TidalCrust
    {
        readonly Dictionary<int, Vector3> contacts = new();
        readonly Vector4[] seeds = new Vector4[8];
        MeshRenderer slide;
        Material original, coating;
        FlockGroup flock;
        GameObject grains;
        Mesh sediment;
        bool consumed;

        public void Bind(MeshCollider surface, FlockGroup group)
        {
            slide = surface.GetComponent<MeshRenderer>();
            flock = group;
            original = slide.sharedMaterial;
            coating = new Material(Resources.Load<Shader>("TidalSlideCrust"));
            coating.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
            coating.SetTexture("_Living", Resources.Load<Texture2D>("Highborne03_StalkedDiatoms"));
            coating.SetTexture("_Film", Resources.Load<Texture2D>("Highborne02_Biofilm"));
            coating.SetTexture("_Sand", Resources.Load<Texture2D>("Highborne01_Schizothrix"));
            BuildSediment(surface);
        }

        public void Place(int index, Vector3 p) => contacts[index] = p;
        public void Remove(int index) => contacts.Remove(index);

        public void ShowFilm()
        {
            if (!slide) return;
            if (contacts.Count == 0)
            {
                slide.sharedMaterial = original;
                return;
            }
            int count = 0;
            foreach (var point in contacts.Values)
            {
                seeds[count++] = point;
                if (count == seeds.Length) break;
            }
            coating.SetVectorArray("_Seeds", seeds);
            coating.SetFloat("_Count", count);
            slide.sharedMaterial = coating;
        }

        public void Grow(float t)
        {
            if (!coating) return;
            coating.SetFloat("_Growth", t);
            if (t >= .22f && !consumed)
            {
                consumed = true;
                foreach (var index in contacts.Keys) flock.SetAgentVisible(index, false);
                grains.SetActive(true);
            }
        }

        public void Clear()
        {
            if (slide) slide.sharedMaterial = original;
            if (coating) coating.SetFloat("_Growth", 0f);
            if (grains) grains.SetActive(false);
            if (consumed && flock)
                foreach (var index in contacts.Keys) flock.SetAgentVisible(index, true);
            consumed = false;
            contacts.Clear();
        }

        public void Dispose()
        {
            Clear();
            if (grains) Object.Destroy(grains);
            if (sediment) Object.Destroy(sediment);
            if (coating) Object.Destroy(coating);
        }

        void BuildSediment(MeshCollider surface)
        {
            var rng = new System.Random(451);
            float Rand() => (float)rng.NextDouble();
            var verts = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            var b = surface.bounds;
            var frame = surface.transform;
            for (int i = 0; i < 1500; i++)
            {
                var start = b.min + new Vector3(Rand()*b.size.x, b.size.y+.02f, Rand()*b.size.z);
                if (!surface.Raycast(new Ray(start, Vector3.down), out var hit, b.size.y+.05f)
                    || hit.normal.y < .35f) continue;
                var n = hit.normal;
                var x = Vector3.Cross(n, Vector3.forward).normalized;
                var z = Vector3.Cross(n, x);
                float size = .002f + .013f * Mathf.Pow(Rand(), 4);
                int first = verts.Count;
                var tag = new Vector2(1, Rand());
                verts.Add(frame.InverseTransformPoint(hit.point + n * size * (.55f + Rand()*.6f)));
                uv.Add(tag);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3 + Rand()*.32f;
                    var rim = x * Mathf.Cos(a) + z * Mathf.Sin(a) * .8f;
                    verts.Add(frame.InverseTransformPoint(hit.point + size * (rim * (.7f + Rand()*.55f) - n*.12f)));
                    uv.Add(tag);
                    tris.Add(first);
                    tris.Add(first + 1 + k);
                    tris.Add(first + 1 + (k+1)%6);
                }
            }
            sediment = new Mesh { name = "Slide sand and pebbles" };
            sediment.SetVertices(verts);
            sediment.SetUVs(2, uv);
            sediment.SetTriangles(tris, 0);
            sediment.RecalculateNormals();
            grains = new GameObject("Highborne sediment");
            grains.transform.SetParent(frame, false);
            grains.AddComponent<MeshFilter>().sharedMesh = sediment;
            var grainRenderer = grains.AddComponent<MeshRenderer>();
            grainRenderer.sharedMaterial = coating;
            grainRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            grains.SetActive(false);
        }
    }
}
