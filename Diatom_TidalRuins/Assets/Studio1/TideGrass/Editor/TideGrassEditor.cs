using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using static Studio1.Vegetation.TideGrass;

namespace Studio1.Vegetation
{
    [CustomEditor(typeof(TideGrass))]
    public class TideGrassEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update(); DrawPropertiesExcluding(serializedObject,"m_Script", ((TideGrass)target).GetComponent<Terrain>() ? "moss" : "grass"); serializedObject.ApplyModifiedProperties();
            var g=(TideGrass)target;
            if(g.GetComponent<MeshFilter>()) BrushUI(g); else EditorGUILayout.HelpBox("Paint Texture → Grass 层。绘制或修改分布后重新烘焙。Distances、Variation、Fade 实时生效。",MessageType.Info);
            if(g.GetComponent<MeshFilter>() && !g.overlay && g.tiles!=null) EditorGUILayout.HelpBox("旧版数据。重新烘焙后启用立面和噪波边缘。",MessageType.Info);
            if(GUILayout.Button("烘焙 / 更新草地")) { painting=false; OnDisable(); Bake(g); }
            if(g.tiles!=null)
            {
                int n=0;
                foreach(var t in g.tiles) n+=t.data.Length;
                EditorGUILayout.LabelField($"{g.tiles.Length} 块 / {n} 张草片");
                EditorGUILayout.ObjectField("颜色 + 覆盖率",g.surface,typeof(Texture2D),false);
                EditorGUILayout.ObjectField("轮廓",g.atlas,typeof(Texture2D),false);
            }
        }
        [MenuItem("Tools/Tide Grass/Add to Selected Terrain")]
        static void Attach()
        {
            var t=Selection.activeGameObject?.GetComponent<Terrain>();
            if(!t) { Debug.LogWarning("请选中 Terrain"); return; }
            if(!t.TryGetComponent<TideGrass>(out _)) Undo.AddComponent<TideGrass>(t.gameObject);
        }

        static string Folder(string name)
        {
            string path=AssetDatabase.GenerateUniqueAssetPath("Assets/"+name);
            AssetDatabase.CreateFolder("Assets",System.IO.Path.GetFileName(path));
            return path;
        }
        [MenuItem("Tools/Tide Grass/Create Patch Demo")]
        static void Demo()
        {
            var folder=Folder("TideGrassDemo");
            var data=new TerrainData {heightmapResolution=65,alphamapResolution=128,size=new Vector3(12,1,12)};
            AssetDatabase.CreateAsset(data,folder+"/Garden.asset");
            TerrainLayer Layer(string label, Color a, Color b)
            {
                var tex=new Texture2D(128,128,TextureFormat.RGBA32,true);
                for(int y=0;y<128;y++)
                for(int x=0;x<128;x++)
                {
                    float u=x*PI/64,v=y*PI/64;
                    float f=.5f+.22f*Sin(u+Cos(v))+.16f*Cos(v*2+Sin(u*3))+.1f*Cos(u*5+v*4);
                    tex.SetPixel(x,y,Color.Lerp(a,b,f));
                }
                tex.Apply();
                AssetDatabase.CreateAsset(tex,folder+"/"+label+".asset");
                var l=new TerrainLayer { diffuseTexture=tex,tileSize=new Vector2(4,4) };
                AssetDatabase.CreateAsset(l,folder+"/"+label+".terrainlayer");
                return l;
            }
            var rock=Layer("Stone",new Color(.26f,.33f,.32f),new Color(.55f,.59f,.52f));
            var grass=Layer("Grass",new Color(.23f,.42f,.23f),new Color(.79f,.87f,.32f));
            data.terrainLayers=new[]{rock,grass};
            var weights=new float[128,128,2];
            for(int z=0;z<128;z++)
            for(int x=0;x<128;x++)
            {
                float side=Abs(x-64+14*Sin(z*.056f));
                float w=SmoothStep(0,1,InverseLerp(.44f,.68f,PerlinNoise(3+x*.046f,7+z*.046f)+side*.003f));
                weights[z,x,1]=w*=InverseLerp(10,25,side);
                weights[z,x,0]=1-w;
            }
            data.SetAlphamaps(0,0,weights);
            var go=Terrain.CreateTerrainGameObject(data);
            go.name="Tide Grass • 12m";
            go.transform.position=new Vector3(-6,0,-6);
            Undo.RegisterCreatedObjectUndo(go,"Grass demo");
            var g=go.AddComponent<TideGrass>();
            g.grass=grass;
            Bake(g);
            Selection.activeGameObject=go;
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        // Generate eight independent silhouettes with overlapping, rounded elliptical leaves.
        static Texture2D Atlas()
        {
            var tex=new Texture2D(512,256,TextureFormat.Alpha8,true,true);
            var pixels=new byte[512*256];
            var rng=new System.Random(817);
            float R()=>(float)rng.NextDouble();
            for(int k=0;k<8;k++)
            {
                int leaves=7+k%5;
                for(int j=0;j<leaves;j++)
                {
                    float a=Lerp(-1.56f,1.56f,(j+.6f*R())/(leaves-.4f));
                    float ca=Cos(a),sa=Sin(a);
                    float length=Lerp(34,49,R())+ca*Lerp(8,29,R());
                    float radius=Lerp(6,12,R());
                    for(int y=5;y<123;y++)
                    for(int x=5;x<123;x++)
                    {
                        float dx=x-64,dy=y-35;
                        float u=(dx*ca-dy*sa)/radius,v=(dx*sa+dy*ca-length*.38f)/(length*.62f);
                        if(u*u+v*v<=1) pixels[(y+128*(k/4))*512+x+128*(k%4)]=255;
                    }
                }
            }
            tex.SetPixelData(pixels,0);
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.Apply(true,true);
            return tex;
        }
        static Texture2D Read(Texture2D src)
        {
            if(!src) return null;
            var rt=RenderTexture.GetTemporary(256,256,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var old=RenderTexture.active;
            try
            {
                Graphics.Blit(src,rt);
                RenderTexture.active=rt;
                var copy=new Texture2D(256,256,TextureFormat.RGBA32,false,true);
                copy.ReadPixels(new Rect(0,0,256,256),0,0);
                copy.Apply();
                return copy;
            }
            finally { RenderTexture.active=old; RenderTexture.ReleaseTemporary(rt); }
        }
        static Texture2D Composite(TerrainData d,int layer)
        {
            int res=Min(1024,d.alphamapResolution);
            var map=new Texture2D(res,res,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp};
            var colors=new Color[res*res];
            var layers=d.terrainLayers;
            for(int z=0;z<res;z++)
            {
                int row=Min(d.alphamapHeight-1,(int)((z+.5f)*d.alphamapHeight/res));
                var weights=d.GetAlphamaps(0,row,d.alphamapWidth,1);
                for(int x=0;x<res;x++)
                {
                    int col=(int)((x+.5f)*d.alphamapWidth/res);
                    colors[z*res+x].a=weights[0,col,layer];
                }
            }
            for(int i=0;i<layers.Length;i++)
            {
                var l=layers[i];
                if(!l) continue;
                var src=Read(l.diffuseTexture);
                for(int z=0;z<res;z++)
                {
                    float v=(z+.5f)/res;
                    var weights=d.GetAlphamaps(0,(int)(v*d.alphamapHeight),d.alphamapWidth,1);
                    for(int x=0;x<res;x++)
                    {
                        float u=(x+.5f)/res;
                        float w=weights[0,(int)(u*d.alphamapWidth),i];
                        if(w<=0) continue;
                        Color c=src ? src.GetPixelBilinear((u*d.size.x+l.tileOffset.x)/l.tileSize.x,
                            (v*d.size.z+l.tileOffset.y)/l.tileSize.y) : Color.white;
                        c*= (Color)l.diffuseRemapMax;
                        c.a=0;
                        colors[z*res+x]+=c*w;
                    }
                }
                if(src) DestroyImmediate(src);
            }
            map.SetPixels(colors); map.Apply();
            return map;
        }

        bool painting;
        float radius=.6f;
        [MenuItem("Tools/Tide Grass/Add to Selected Meshes")]
        static void AddMeshes()
        {
            foreach(var go in Selection.gameObjects)
            foreach(var mf in go.GetComponentsInChildren<MeshFilter>())
                if(mf.sharedMesh && mf.GetComponent<MeshRenderer>() && !mf.GetComponent<TideGrass>())
                    Undo.AddComponent<TideGrass>(mf.gameObject);
        }
        void BrushUI(TideGrass g)
        {
            EditorGUILayout.HelpBox("在 Scene 窗口左键画草，Shift 擦除，Alt 旋转视图。退出绘制后烘焙。墙面和地面分开刷。旧笔迹按朝上处理。",MessageType.Info);
            if(GUILayout.Button("应用湿石苔藓预设（保留笔迹）"))
            {
                Undo.RecordObject(g,"Wet moss");
                g.moss=new Color(.41f,.54f,.29f); g.deepMoss=new Color(.09f,.22f,.18f);
                g.mossTint=.92f; g.groundTint=.83f; g.variation=.29f;
                g.clustersPerMeter2=52; g.cards=1; g.width=.25f; g.patchiness=.35f;
                g.erosion=.81f; g.rimDepth=.84f; g.exposure=.78f;
                PrefabUtility.RecordPrefabInstancePropertyModifications(g);
                EditorUtility.SetDirty(g);
            }
            painting=GUILayout.Toggle(painting,"绘制草地", "Button");
            radius=EditorGUILayout.Slider("半径 (m)",radius,.05f,4);
            if(GUILayout.Button("清空笔迹（可撤销）"))
            {
                Undo.RecordObject(g,"Clear stamps");
                g.strokes.Clear();
                EditorUtility.SetDirty(g);
            }
        }
        GameObject proxy;
        MeshCollider colliderProxy;
        void OnDisable() { if(proxy) DestroyImmediate(proxy); }
        static MeshCollider Proxy(TideGrass g)
        {
            var go=new GameObject("Grass surface query"){hideFlags=HideFlags.HideAndDontSave,layer=2};
            go.transform.SetPositionAndRotation(g.transform.position,g.transform.rotation); go.transform.localScale=g.transform.lossyScale;
            var c=go.AddComponent<MeshCollider>();
            c.sharedMesh=g.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            return c;
        }
        void OnSceneGUI()
        {
            var g=(TideGrass)target;
            if(!painting || !g.GetComponent<MeshFilter>() || Application.isPlaying)
            {
                OnDisable();
                return;
            }
            if(!proxy) { colliderProxy=Proxy(g); proxy=colliderProxy.gameObject; }
            foreach(var s in g.strokes)
            {
                Handles.color=s.erase ? new Color(1,.2f,0,.12f) : new Color(.55f,1,.1f,.13f);
                Handles.DrawSolidDisc(g.transform.TransformPoint(s.local)+Facing(g,s)*.01f,Facing(g,s),s.radius);
            }
            var e=Event.current;
            if(e.alt) return;
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if(!colliderProxy.Raycast(HandleUtility.GUIPointToWorldRay(e.mousePosition),out var h,10000)) return;
            Handles.color=e.shift? Color.red:Color.green;
            Handles.DrawWireDisc(h.point,h.normal,radius);
            HandleUtility.Repaint();
            if(e.button!=0 || (e.type!=EventType.MouseDown && e.type!=EventType.MouseDrag)) return;
            var list=g.strokes;
            if(e.type==EventType.MouseDown || list.Count==0 ||
                Vector3.Distance(g.transform.TransformPoint(list[list.Count-1].local),h.point)>radius*.22f)
            {
                Undo.RecordObject(g,"Paint grass");
                list.Add(new Stamp {facing=g.transform.InverseTransformDirection(h.normal),local=g.transform.InverseTransformPoint(h.point),radius=radius,erase=e.shift});
                PrefabUtility.RecordPrefabInstancePropertyModifications(g);
                EditorUtility.SetDirty(g);
            }
            e.Use();
        }

        static Vector3 Facing(TideGrass g,Stamp s) => s.facing.sqrMagnitude<.001f ? Vector3.up :
            g.transform.TransformDirection(s.facing).normalized;

        static Texture2D MeshField(TideGrass g,Bounds box,Dictionary<Vector3Int,List<Card>> groups,out Mesh overlay)
        {
            var mesh=g.GetComponent<MeshFilter>().sharedMesh;
            var vertices=mesh.vertices;
            var indices=mesh.triangles;
            var originalUV=mesh.uv;
            var world=System.Array.ConvertAll(vertices,g.transform.TransformPoint);
            var points=g.strokes.ConvertAll(s=>g.transform.TransformPoint(s.local));
            var axes=g.strokes.ConvertAll(s=>Facing(g,s));
            // Recover the actual slope of pre-upgrade strokes where possible.
            if(g.strokes.Exists(s=>s.facing.sqrMagnitude<.001f))
            {
                var proxy=Proxy(g);
                try
                {
                    for(int j=0;j<points.Count;j++)
                        if(g.strokes[j].facing.sqrMagnitude<.001f &&
                           proxy.Raycast(new Ray(points[j]+Vector3.up*.015f,Vector3.down),out var h,.035f))
                            axes[j]=h.normal;
                }
                finally { DestroyImmediate(proxy.gameObject); }
            }
            var xyz=new List<Vector3>();
            var normals=new List<Vector3>();
            var uv0=new List<Vector2>();
            var materials=new List<int>();
            var tris=new List<int>();
            float area=0;
            int sub=0,end=(int)mesh.GetIndexCount(0);
            for(int i=0;i<indices.Length;i+=3)
            {
                while(i>=end && sub+1<mesh.subMeshCount) end+=(int)mesh.GetIndexCount(++sub);
                var a=world[indices[i]]; var b=world[indices[i+1]]; var c=world[indices[i+2]];
                var cross=Vector3.Cross(b-a,c-a);
                var n=cross.normalized;
                if(g.transform.localToWorldMatrix.determinant<0) n=-n;
                if(n.sqrMagnitude<.5f) continue;
                var bounds=new Bounds(a,Vector3.zero); bounds.Encapsulate(b); bounds.Encapsulate(c);
                bool near=false;
                for(int j=0;j<points.Count;j++)
                {
                    var stroke=g.strokes[j];
                    if(!stroke.erase && Vector3.Dot(n,axes[j])>.42f && bounds.SqrDistance(points[j])<1.5f*stroke.radius*stroke.radius)
                    {near=true;break;}
                }
                if(!near) continue;
                area+=cross.magnitude*.5f;
                materials.Add(sub);
                for(int k=0;k<3;k++)
                {
                    int id=indices[i+k];
                    tris.Add(xyz.Count); xyz.Add(vertices[id]);
                    normals.Add(g.transform.localToWorldMatrix.transpose.MultiplyVector(n).normalized);
                    uv0.Add(originalUV.Length==vertices.Length ? originalUV[id] : Vector2.zero);
                }
            }
            if(area*g.clustersPerMeter2>600000) throw new System.InvalidOperationException("绘制面过大，请按模型分块或降低密度。");
            overlay=new Mesh{name="Moss surface"};
            if(xyz.Count>65535) overlay.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            if(xyz.Count==0)
            {
                var blank=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                blank.SetPixels32(new Color32[4]); blank.Apply();
                return blank;
            }
            // Generate charts in physical metres, including non-uniformly scaled walls.
            var pos=xyz.ConvertAll(p=>g.transform.TransformPoint(p)-box.min);
            // Share coplanar edges during charting, then restore one UV per corner.
            var shared=new Dictionary<(Vector3,Vector3),int>();
            var chartIndices=new int[xyz.Count];
            for(int j=0;j<xyz.Count;j++)
            {
                var key=(pos[j],normals[j]);
                if(!shared.TryGetValue(key,out int id)) shared[key]=id=j;
                chartIndices[j]=id;
            }
            overlay.SetVertices(pos); overlay.SetTriangles(chartIndices,0);
            overlay.SetNormals(normals.ConvertAll(n=>g.transform.worldToLocalMatrix.transpose.MultiplyVector(n).normalized));
            UnwrapParam.SetDefaults(out var unwrap);
            unwrap.packMargin=.012f;
            var uv=Unwrapping.GeneratePerTriangleUV(overlay,unwrap);
            if(uv.Length!=xyz.Count) throw new System.InvalidOperationException("无法展开苔藓 UV");
            overlay.SetVertices(xyz); overlay.SetTriangles(tris,0); overlay.SetNormals(normals); overlay.uv2=uv; overlay.RecalculateBounds();
            int res=Clamp(NextPowerOfTwo(CeilToInt(Sqrt(area)*75)),128,1024);
            var field=new Texture2D(res,res,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[res*res];
            var mats=g.GetComponent<MeshRenderer>().sharedMaterials;
            var sources=new Texture2D[mats.Length];
            var noise=new Texture2D(2,2,TextureFormat.RGB24,false,true);
            var rng=new System.Random(g.seed);
            float R()=>(float)rng.NextDouble();
            Color Space(Color col)=>QualitySettings.activeColorSpace==ColorSpace.Linear ? col.linear : col;
            var deep=Space(g.deepMoss); var light=Space(g.moss);
            var candidates=new List<int>();
            try
            {
                string path="Assets/Studio1/TideGrass/Editor/noisecloud.jpg";
                bool loaded=System.IO.File.Exists(path) && noise.LoadImage(System.IO.File.ReadAllBytes(path));
                float Cloud(float x,float y)=>loaded ? Clamp01(.5f+(noise.GetPixelBilinear(PingPong(x,1),PingPong(y,1)).r-.715f)*2.05f) : PerlinNoise(x*9+33,y*9+51);
                for(int m=0;m<mats.Length;m++) if(mats[m]) sources[m]=Read(mats[m].mainTexture as Texture2D);
                for(int i=0;i<xyz.Count;i+=3)
                {
                    var a=pos[i]; var ab=pos[i+1]-a; var ac=pos[i+2]-a;
                    var cross=Vector3.Cross(ab,ac);
                    var n=cross.normalized;
                    if(g.transform.localToWorldMatrix.determinant<0) n=-n;
                    bool wall=n.y<.55f;
                    int mi=materials[i/3];
                    var mat=mi<mats.Length ? mats[mi] : null;
                    var tex=mat ? sources[mi] : null;
                    Color baseColor=mat && (mat.HasProperty("_BaseColor")||mat.HasProperty("_Color")) ? Space(mat.color) : Color.white;
                    var scale=tex ? mat.mainTextureScale : Vector2.one;
                    var offset=tex ? mat.mainTextureOffset : Vector2.zero;
                    candidates.Clear();
                    for(int j=0;j<points.Count;j++)
                        if(Vector3.Dot(axes[j],n)>.42f && Abs(Vector3.Dot(points[j]-box.min-a,n))<Max(.025f,.33f*g.strokes[j].radius)) candidates.Add(j);
                    if(candidates.Count==0) continue;
                    Color Paint(float u,float v,out float center)
                    {
                        var local=a+ab*u+ac*v;
                        var p=box.min+local;
                        center=0; float coverage=0;
                        foreach(int j in candidates)
                        {
                            var st=g.strokes[j];
                            float dist=(p-points[j]).sqrMagnitude/(st.radius*st.radius);
                            if(dist>1.44f) continue;
                            float f=1-InverseLerp(.42f,1.18f,Sqrt(dist));
                            float weight=1-SmoothStep(0,1,Clamp01(Sqrt(dist)));
                            center=st.erase ? Min(center,1-f) : Max(center,weight);
                            coverage=st.erase ? Min(coverage,1-f) : Max(coverage,f);
                        }
                        if(coverage<=0) return Color.clear;
                        float x=(local.x+local.z*.73f)/g.noiseScale;
                        float y=(wall ? local.y*.55f : local.z)/g.noiseScale;
                        float broad=Cloud(x*.42f+.13f,y*.42f+.31f);
                        float fine=Cloud(x*2.1f,y*2.1f);
                        float detail=Cloud(x*5.3f,y*4.7f);
                        float breakup=(broad-.5f)*.48f+(fine-.5f)*.65f+(detail-.5f)*.32f;
                        float mask=coverage+g.erosion*breakup*Min(1,coverage*4);
                        float alpha=SmoothStep(0,1,InverseLerp(.06f,.48f,mask));
                        float body=SmoothStep(0,1,InverseLerp(.27f,.77f,mask));
                        var coord=uv0[i]+(uv0[i+1]-uv0[i])*u+(uv0[i+2]-uv0[i])*v;
                        coord=Vector2.Scale(coord,scale)+offset;
                        Color rock=tex ? baseColor*tex.GetPixelBilinear(coord.x,coord.y) : baseColor;
                        Color pigment=Color.Lerp(deep,light,Clamp01(.12f+.74f*broad+.24f*fine));
                        Color col=Color.Lerp(rock,pigment,g.mossTint);
                        col=Color.Lerp(col,deep*.48f,(1-body)*g.rimDepth);
                        col*=.76f+.34f*fine+.12f*detail;
                        col.a=alpha;
                        return col;
                    }
                    var q=uv[i]; var dx=uv[i+1]-q; var dy=uv[i+2]-q;
                    float det=dx.x*dy.y-dx.y*dy.x;
                    if(Abs(det)<1e-12f) continue;
                    var low=Vector2.Min(q,Vector2.Min(uv[i+1],uv[i+2]))*res;
                    var high=Vector2.Max(q,Vector2.Max(uv[i+1],uv[i+2]))*res;
                    for(int y=Max(0,FloorToInt(low.y));y<Min(res,CeilToInt(high.y));y++)
                    for(int x=Max(0,FloorToInt(low.x));x<Min(res,CeilToInt(high.x));x++)
                    {
                        Vector2 t=new Vector2((x+.5f)/res,(y+.5f)/res)-q;
                        float u=(t.x*dy.y-t.y*dy.x)/det,v=(dx.x*t.y-dx.y*t.x)/det;
                        if(u>=0 && v>=0 && u+v<=1) pixels[y*res+x]=Paint(u,v,out _);
                    }
                    int samples=FloorToInt(cross.magnitude*.5f*g.clustersPerMeter2*(wall?g.wallDensity:1)+R());
                    for(int j=0;j<samples;j++)
                    {
                        float u=R(),v=R();
                        if(u+v>1){u=1-u;v=1-v;}
                        var color=Paint(u,v,out float center);
                        if(color.a<.12f) continue;
                        var root=a+ab*u+ac*v;
                        float p=PerlinNoise(23+(root.x+.61f*root.y)/g.patchScale,11+(root.z+.83f*root.y)/g.patchScale);
                        if(R()>color.a*Lerp(1,SmoothStep(0,1,InverseLerp(.18f,.62f,p)),g.patchiness)) continue;
                        var key=Vector3Int.FloorToInt(root/g.chunkSize);
                        if(!groups.TryGetValue(key,out var list)) groups[key]=list=new List<Card>();
                        float edge=Max(1-color.a,wall?.54f:0);
                        if(Min(u,Min(v,1-u-v))*Min(ab.magnitude,ac.magnitude)<g.width*.35f)
                            edge=Max(edge,.55f);
                        float rank=R()*Lerp(1,.16f,edge);
                        float width=g.width*Lerp(.69f,1.26f,R())*(wall?.58f:1)*Lerp(.58f,1,color.a);
                        width*=Lerp(g.edgeScale,g.centerScale,center);
                        int id=rng.Next(1,9);
                        list.Add(new Card{root=root,normal=n,fieldUV=q+dx*u+dy*v,
                            style=new Vector4(width*Lerp(.78f,1.09f,R()),id*(R()<.5f?-1:1),(wall?PI:0)+R()*.94f-.47f,R()*2-1),
                            priority=new Vector2(Clamp01(rank),edge)});
                    }
                }
                // One pixel gutter for bilinear samples at UV seams.
                var filled=(Color32[])pixels.Clone();
                for(int j=res+1;j<pixels.Length-res-1;j++)
                {
                    if(pixels[j].a!=0 || j%res==0 || j%res==res-1) continue;
                    var c=pixels[j-1];
                    if(pixels[j+1].a>c.a) c=pixels[j+1];
                    if(pixels[j-res].a>c.a) c=pixels[j-res];
                    if(pixels[j+res].a>c.a) c=pixels[j+res];
                    filled[j]=c;
                }
                field.SetPixels32(filled); field.Apply(false,true);
                return field;
            }
            finally
            {
                DestroyImmediate(noise);
                foreach(var tex in sources) if(tex) DestroyImmediate(tex);
            }
        }

        [MenuItem("Tools/Tide Grass/Create Mesh Demo")]
        static void DemoMesh()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(go,"Grass mesh demo");
            go.name="Grass demo - stone";
            go.transform.localScale=new Vector3(6,.3f,4);
            go.transform.position=Vector3.down*.15f;
            var g=go.AddComponent<TideGrass>();
            for(int i=0;i<18;i++)
            {
                float x=-2.9f+i*.34f;
                g.strokes.Add(new Stamp {local=new Vector3(x/6,.5f,(1.46f+.32f*Sin(i*.65f))/4),radius=.58f+.27f*Cos(i*.73f)});
                if(i<6 || i>13) g.strokes.Add(new Stamp {local=new Vector3(x/6,.5f,-.37f),radius=.8f});
            }
            Bake(g);
            Selection.activeGameObject=go;
            SceneView.lastActiveSceneView?.FrameSelected();
        }
        static void Bake(TideGrass g)
        {
            var terrain=g.GetComponent<Terrain>();
            var d=terrain ? terrain.terrainData : null;
            int layer=d ? System.Array.IndexOf(d.terrainLayers,g.grass) : -1;
            if(d && (!g.grass || layer<0)) { Debug.LogWarning("请指定 Terrain 已有的草地层"); return; }
            if(!d && (!g.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || !g.GetComponent<MeshRenderer>()))
            { Debug.LogWarning("需要 MeshFilter 和 MeshRenderer"); return; }
            var shader=Shader.Find("Studio1/TideGrass");
            if(!shader) { Debug.LogError("Missing TideGrass shader"); return; }
            {
                Bounds b=d ? new Bounds(g.transform.position+d.size*.5f,d.size) : g.GetComponent<MeshRenderer>().bounds;
                var size=b.size;
                if(d && (size.x*size.z*g.clustersPerMeter2>500000 || size.x*size.z<=0))
                { Debug.LogWarning("请分块后烘焙，或降低密度"); return; }
                Mesh overlay=null;
                var groups=new Dictionary<Vector3Int,List<Card>>();
                var map=d ? Composite(d,layer) : MeshField(g,b,groups,out overlay);
                float Weight(float x,float z) => x<0||z<0||x>size.x||z>size.z ? 0 :
                    map.GetPixelBilinear(x/size.x,z/size.z).a;
                
                var rng=new System.Random(g.seed);
                float R()=>(float)rng.NextDouble();
                float step=1/Sqrt(g.clustersPerMeter2);
                if(d) for(float j=0;j<size.z;j+=step)
                for(float i=0;i<size.x;i+=step)
                {
                    float x=i+R()*step,z=j+R()*step;
                    float a=Weight(x,z);
                    if(a<.08f) continue;
                    float p=PerlinNoise(23+x/g.patchScale,11+z/g.patchScale);
                    float keep=Lerp(1,SmoothStep(0,1,InverseLerp(.22f,.65f,p)),g.patchiness);
                    if(R()>a*keep) continue;
                    float u=x/size.x,v=z/size.z;
                    Vector3 root,n;
                    float sharp=0;
                        if(d.IsHole(Min((int)(u*d.holesResolution),d.holesResolution-1),Min((int)(v*d.holesResolution),d.holesResolution-1))) continue;
                        root=new Vector3(x,d.GetInterpolatedHeight(u,v),z);
                        n=d.GetInterpolatedNormal(u,v);
                    float edge=0;
                    for(int k=0;k<4;k++)
                    {
                        float dx=k==0?g.width:k==1?-g.width:0,dz=k==2?g.width:k==3?-g.width:0;
                        edge=Max(edge,Abs(a-Weight(x+dx,z+dz)));
                        Vector3 next=n;
                        if(d) next=d.GetInterpolatedNormal(Clamp01((x+dx)/size.x),Clamp01((z+dz)/size.z));
                        sharp=Max(sharp,1-Vector3.Dot(n,next));
                    }
                    edge=Clamp01(Max(edge*1.6f,Max((1-n.y)*2,sharp*3)));
                    var key=new Vector3Int((int)x/g.chunkSize,0,(int)z/g.chunkSize);
                    if(!groups.TryGetValue(key,out var list)) groups[key]=list=new List<Card>();
                    float rank=R()*Lerp(1,.115f,edge);
                    float scale=g.width*Lerp(.68f,1.32f,R());
                    scale*=Lerp(g.edgeScale,g.centerScale,Clamp01(a));
                    list.Add(new Card {root=root,normal=n,
                        style=new Vector4(scale*Lerp(.82f,1.1f,R()),rng.Next(1,9)*(R()<.5f?-1:1),R()*.76f-.38f,R()*2-1),
                        priority=new Vector2(Clamp01(rank),edge)});
                }
                var result=new List<Tile>();
                foreach(var list in groups.Values)
                {
                    list.Sort((a,c)=>a.priority.x.CompareTo(c.priority.x));
                    Bounds bounds=new Bounds(list[0].root,Vector3.zero);
                    foreach(var card in list) bounds.Encapsulate(card.root);
                    bounds.Expand(g.width*3);
                    result.Add(new Tile {bounds=bounds,data=list.ToArray()});
                }
                const string folder="Assets/TideGrassBakes";
                if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","TideGrassBakes");
                var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/LeavesRoundV3.asset");
                if(!atlas){ atlas=Atlas(); AssetDatabase.CreateAsset(atlas,folder+"/LeavesRoundV3.asset"); }
                AssetDatabase.CreateAsset(map,AssetDatabase.GenerateUniqueAssetPath(folder+"/Field.asset"));
                if(overlay) AssetDatabase.CreateAsset(overlay,AssetDatabase.GenerateUniqueAssetPath(folder+"/MossSurface.asset"));
                Undo.RecordObject(g,"Bake grass");
                g.heights=null; g.overlay=overlay;
                g.groundShader=Shader.Find("Studio1/TideGrassGround");
                g.ResetCache();
                g.shader=shader; g.atlas=atlas; g.surface=map;
                g.bakedSize=size; g.offset=b.min-g.transform.position; g.tiles=result.ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(g);
                EditorUtility.SetDirty(g);
                AssetDatabase.SaveAssets();
                SceneView.RepaintAll();
                Debug.Log($"Tide Grass: {result.Count} chunks",g);
            }
        }
    }
}

