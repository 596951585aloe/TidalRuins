using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Studio1.Vegetation
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class TideGrass : MonoBehaviour
    {
        public TerrainLayer grass;
        public Color moss = new Color(.39f,.51f,.28f);
        [Range(0,1)] public float mossTint = .83f;
        [Serializable] public struct Stamp { public Vector3 local, facing; public float radius; public bool erase; }
        [HideInInspector] public List<Stamp> strokes = new List<Stamp>();
        [HideInInspector] public Vector3 bakedSize, offset;
        [Header("Mesh moss")]
        public Color deepMoss = new Color(.105f,.23f,.18f);
        [Range(.1f,4)] public float noiseScale=1.15f;
        [Range(0,1)] public float erosion=.68f;
        [Range(0,1)] public float rimDepth=.74f;
        [Range(0,1)] public float wallDensity=.34f;
        [HideInInspector] public float fineLeaves=.26f;
        [Range(.15f,1.5f)] public float exposure=.8f;
        [HideInInspector] public Mesh overlay;
        public Camera view;
        public int seed = 31;
        [Range(.2f, 160)] public float clustersPerMeter2 = 40;
        [Range(.08f, .85f)] public float width = .26f;
        [HideInInspector] public int cards = 1;
        [Range(.1f,2f)] public float centerScale=1.18f;
        [Range(.1f,2f)] public float edgeScale=.78f;
        [Range(0, 1)] public float patchiness = .68f;
        [Range(.3f, 5)] public float patchScale = 1.65f;
        [Range(2, 8)] public int chunkSize = 4;
        public Vector3 distances = new Vector3(4, 9, 16);
        [Range(.1f, 2)] public float fadeSeconds = .45f;
        [Range(1, 8)] public int uploadsPerFrame = 2;
        [Range(0, .45f)] public float variation = .18f;
        [HideInInspector] public Texture2D surface, atlas;
        [HideInInspector] public Shader shader;
        [Serializable] public struct Card
        {
            public Vector3 root, normal;
            public Vector4 style; // width, signed tile, rotation, brightness
            public Vector2 fieldUV; public Vector2 priority; // retention rank, boundary weight
        }
        [Serializable] public class Tile
        {
            public Bounds bounds;
            public Card[] data;
            [NonSerialized] public Mesh mesh;
            [NonSerialized] public float amount;
            [NonSerialized] public int count;
        }
        [HideInInspector] public Tile[] tiles;
        readonly Plane[] planes = new Plane[6];
        readonly Plane[] other = new Plane[6];
        MaterialPropertyBlock props;
        [Range(0,1)] public float groundTint=.68f;
        [HideInInspector] public Texture2D heights;
        [HideInInspector] public Shader groundShader;
        Material groundMat;
        Material mat;
        Vector3 lastRight = Vector3.right;

        static void Release(UnityEngine.Object o)
        {
            if (!o) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
        public void ResetCache()
        {
            if (tiles != null) foreach (var t in tiles)
            {
                Release(t.mesh);
                t.mesh = null;
                t.amount = t.count = 0;
            }
            Release(groundMat); groundMat=null; Release(mat);
            mat = null;
        }
        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= RefreshView;
#endif
            ResetCache();
        }

        static Mesh Upload(Tile t)
        {
            int n = t.data.Length * 4;
            var p = new Vector3[n];
            var normals = new Vector3[n];
            var uv = new Vector4[n];
            var style = new Vector4[n];
            var coords=new Vector2[n]; var indices = new int[n / 4 * 6];
            for (int i=0; i<n; i++)
            {
                var c = t.data[i/4];
                p[i] = c.root;
                normals[i] = c.normal;
                uv[i] = new Vector4(i%2, (i/2)%2, c.priority.x, c.priority.y);
                style[i] = c.style; coords[i]=c.fieldUV;
                if (i%4 != 0) continue;
                int j = i/4*6;
                indices[j]=i; indices[j+1]=i+2; indices[j+2]=i+1;
                indices[j+3]=i+1; indices[j+4]=i+2; indices[j+5]=i+3;
            }
            var m = new Mesh { name="TideGrass chunk", hideFlags=HideFlags.HideAndDontSave };
            if (n>65535) m.indexFormat=IndexFormat.UInt32;
            m.vertices=p; m.normals=normals;
            m.SetUVs(0,uv); m.SetUVs(1,style); m.SetUVs(2,coords);
            m.SetIndices(indices,MeshTopology.Triangles,0,false);
            m.bounds=t.bounds;
            return m;
        }
        #if UNITY_EDITOR
        Matrix4x4 lastView;
        void OnEnable() => UnityEditor.EditorApplication.update += RefreshView;
        void RefreshView()
        {
            if (Application.isPlaying || !this || !UnityEditor.SceneView.lastActiveSceneView) return;
            var camera=UnityEditor.SceneView.lastActiveSceneView.camera;
            if (!camera) return;
            var vp=camera.projectionMatrix*camera.worldToCameraMatrix;
            if(lastView==vp) return;
            lastView=vp;
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif
        void LateUpdate()
        {
            Camera cam = view ? view : Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView)
                cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            if (!cam || !shader || !surface || !atlas || tiles==null) return;
            props ??= new MaterialPropertyBlock();
            if (!mat) mat = new Material(shader) { hideFlags=HideFlags.HideAndDontSave };
            var tr=cam.transform;
            var origin=transform.position+offset;
            var size=Vector3.Max(bakedSize,Vector3.one*.001f);
            mat.SetFloat("_Mapped",overlay ? 1 : 0);
            mat.SetFloat("_Exposure",exposure);
            mat.SetTexture("_Ground",surface);
            mat.SetTexture("_Leaves",atlas);
            mat.SetVector("_Field",new Vector4(origin.x,origin.z,1/size.x,1/size.z));
            mat.SetVector("_Look",-tr.forward);
            var right=Vector3.ProjectOnPlane(tr.right,Vector3.up);
            if (right.sqrMagnitude>.001f) lastRight=right.normalized;
            mat.SetVector("_Right",lastRight);
            mat.SetFloat("_Variation",variation);
            bool stereo=cam.stereoEnabled;
            if (stereo)
            {
                void Eye(Camera.StereoscopicEye e, Plane[] dst) =>
                    GeometryUtility.CalculateFrustumPlanes(cam.GetStereoProjectionMatrix(e)*cam.GetStereoViewMatrix(e),dst);
                Eye(Camera.StereoscopicEye.Left,planes);
                Eye(Camera.StereoscopicEye.Right,other);
            }
            else GeometryUtility.CalculateFrustumPlanes(cam,planes);
            if((heights || overlay) && TryGetComponent<MeshRenderer>(out var meshRenderer) && !meshRenderer.enabled) return;
            if(groundTint>0 && (heights || overlay) && groundShader)
            {
                
                if(!groundMat) groundMat=new Material(groundShader){hideFlags=HideFlags.HideAndDontSave};
                groundMat.SetTexture("_Ground",surface);
                groundMat.SetTexture("_Heights",heights);
                groundMat.SetVector("_Field",new Vector4(origin.x,origin.z,1/size.x,1/size.z));
                groundMat.SetVector("_Limits",new Vector4(origin.y,Mathf.Max(size.y,.001f),
                    Mathf.Max(size.x/surface.width,size.z/surface.height)*1.6f,groundTint));
                groundMat.SetFloat("_Mapped",overlay ? 1 : 0);
                groundMat.SetFloat("_Exposure",exposure);
                var source=overlay ? overlay : GetComponent<MeshFilter>().sharedMesh;
                if(source)
                    for(int sub=0;sub<source.subMeshCount;sub++)
                        Graphics.DrawMesh(source,transform.localToWorldMatrix,groundMat,gameObject.layer,
                            cam,sub,null,ShadowCastingMode.Off,true,null,LightProbeUsage.Off);
            }
            int budget=Application.isPlaying ? uploadsPerFrame : int.MaxValue;
            foreach(var t in tiles)
            {
                var b=t.bounds;
                b.center+=origin;
                float d=Mathf.Sqrt(b.SqrDistance(tr.position));
                if (d>distances.z+chunkSize)
                {
                    if(t.mesh) { Release(t.mesh); t.mesh=null; t.count=0; }
                    t.amount=0;
                    continue;
                }
                if (!GeometryUtility.TestPlanesAABB(planes,b) && !(stereo && GeometryUtility.TestPlanesAABB(other,b))) continue;
                float goal=d<distances.x ? 1 : d<distances.y ? .55f : d<distances.z ? .22f : 0;
                if (!t.mesh)
                {
                    if(goal==0 || budget--<=0) continue;
                    t.mesh=Upload(t);
                }
                t.amount=Application.isPlaying ? Mathf.MoveTowards(t.amount,goal,Time.unscaledDeltaTime/fadeSeconds) : goal;
                // A rank starts fading at rank - .12 and is opaque at rank.
                float threshold=t.amount*1.12f;
                int lo=0, hi=t.data.Length;
                while(lo<hi)
                {
                    int mid=(lo+hi)/2;
                    if(t.data[mid].priority.x<threshold) lo=mid+1;
                    else hi=mid;
                }
                if(lo==0) continue;
                if(lo!=t.count)
                {
                    t.count=lo;
                    t.mesh.SetSubMesh(0,new SubMeshDescriptor(0,6*lo)
                        { bounds=t.bounds,vertexCount=lo*4 },MeshUpdateFlags.DontRecalculateBounds);
                }
                props.SetFloat("_Amount",threshold);
                Graphics.DrawMesh(t.mesh,Matrix4x4.Translate(origin),mat,gameObject.layer,cam,0,props,
                    ShadowCastingMode.Off,true,null,LightProbeUsage.Off);
            }
        }
    }
}





