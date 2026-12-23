using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Diatom.Tides.Editor
{
    public static class PoolBuilder
    {
        const string Root="Assets/DiatomDemo/TidePool/";
        const string ScenePath=Root+"SunCourt.unity";
        static readonly Vector3 L = new Vector3(-.49f,.54f,.7f).normalized;
        static Texture2D Import(string file,bool normal)
        {
            string path=Root+"Textures/"+file+".png";
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            imp.sRGBTexture=false;
            imp.wrapMode=TextureWrapMode.Repeat;
            imp.mipmapEnabled=true;
            imp.maxTextureSize=512;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static T Save<T>(T a,string file) where T:Object
        {
            var path=Root+file;
            a.name=System.IO.Path.GetFileNameWithoutExtension(file);
            var old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!old){ AssetDatabase.CreateAsset(a,path); return a; }
            EditorUtility.CopySerialized(a,old);
            Object.DestroyImmediate(a);
            EditorUtility.SetDirty(old);
            return old;
        }

        static Cubemap Sky(Vector3 lightDirection,string folder="")
        {
            const int size=256;
            var cube=new Cubemap(size,TextureFormat.RGBAHalf,true);
            var axes=new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
            var rights=new[]{Vector3.back,Vector3.forward,Vector3.right,Vector3.right,Vector3.right,Vector3.left};
            for(int f=0;f<6;f++){
                Color[] px=new Color[size*size];
                var down=Vector3.Cross(rights[f],axes[f]);
                for(int y=0;y<size;y++) for(int x=0;x<size;x++){
                    var d=(axes[f]+rights[f]*((x+.5f)*2/size-1)+down*((y+.5f)*2/size-1)).normalized;
                    float dot=Max(0,Vector3.Dot(d,lightDirection));
                    Color c=Color.Lerp(new Color(.8f,.94f,.95f),new Color(.075f,.38f,.73f),Pow(Max(0,d.y),.44f));
                    if(d.y>0){
                        float u=43+d.x*2/(.2f+d.y),v=37+d.z*2/(.2f+d.y);
                        float noise=.57f*PerlinNoise(u,v)+.28f*PerlinNoise(u*2.5f,v*2.5f)+.15f*PerlinNoise(6*u,6*v);
                        c=Color.Lerp(c,new Color(1.12f,1.08f,.94f),SmoothStep(0,1,InverseLerp(.48f,.74f,noise))*Clamp01(d.y*8));
                        c+=new Color(1,.88f,.62f)*(.38f*Pow(dot,12)+2*Pow(dot,500)+7*Pow(dot,3200));
                        // Atmospheric silhouettes are part of the distant sky, with no extra draws.
                        for(int layer=0;layer<2;layer++){
                            float ridge=34+d.x*4+layer*17,z=23+d.z*4;
                            float profile=.27f*PerlinNoise(ridge,z)+.046f*PerlinNoise(ridge*5,z*5)
                                +.015f*PerlinNoise(ridge*14,z*14)-.072f-layer*.047f;
                            profile*=.45f+SmoothStep(0,1,InverseLerp(0,.84f,Abs(d.x+.5f)));
                            Color haze=layer==0?new Color(.41f,.65f,.72f):new Color(.20f,.44f,.50f);
                            c=Color.Lerp(c,haze,Clamp01((profile-d.y)*160)*(.68f+1.4f*d.y));
                        }
                    }else c=Color.Lerp(c,new Color(.06f,.24f,.26f),Clamp01(-d.y*8));
                    c.a=1; px[y*size+x]=c;
                }
                cube.SetPixels(px,(CubemapFace)f);
            }
            cube.Apply(true); return Save(cube,folder+"TradeWinds.asset");
        }

        class Shape
        {
            readonly List<Vector3> pos=new();
            readonly List<int> indices=new();
            readonly List<Color> colors=new();
            public void Tri(Vector3 a,Vector3 b,Vector3 c,Color color)
            {
                int start=pos.Count;
                pos.Add(a);pos.Add(b);pos.Add(c);
                for(int j=0;j<3;j++){indices.Add(start+j);colors.Add(color);}
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
            {
                Tri(a,b,c,color);Tri(c,d,a,color);
            }
            // Three rings give each stone a broad flat crown and a chipped bevel.
            public void Stone(Vector3 p,Vector3 size,Color tint,int sides=8,float angle=0,float rough=.15f)
            {
                var rings=new Vector3[3,sides];
                for(int j=0;j<sides;j++){
                    float theta=2*PI*j/sides+(sides==4?PI/4:0);
                    float width=(sides==4?1.414214f:1)*(.5f+Random.Range(-rough,rough)*.45f);
                    for(int r=0;r<3;r++){
                        float k=width*(r==2?(sides==4?.93f:.72f):1);
                        var q=new Vector3(k*Cos(theta),r==0?-.5f:r==1?.30f:.5f+Random.Range(-rough,rough)*.3f,k*Sin(theta));
                        rings[r,j]=p+Quaternion.Euler(0,angle,0)*Vector3.Scale(q,size);
                    }
                }
                for(int j=0;j<sides;j++){
                    int k=(j+1)%sides;
                    for(int r=0;r<2;r++)
                        Quad(rings[r,j],rings[r+1,j],rings[r+1,k],rings[r,k],tint);
                    Tri(p+Vector3.up*size.y*.5f,rings[2,k],rings[2,j],tint);
                }
            }
            public MeshRenderer Create(string name,Transform parent,Material m)
            {
                var mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                mesh.SetVertices(pos);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                mesh=Save(mesh,name+".asset");
                var g=new GameObject(name);
                g.transform.SetParent(parent,false);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=m;
                g.AddComponent<MeshCollider>().sharedMesh=mesh;
                return r;
            }
        }

        static float Floor(float x,float z)
        {
            float r=Sqrt(x*x*.8f+z*z);
            float edge=SmoothStep(0,1,InverseLerp(1.4f,6,r+.6f*Sin(z*1.7f)+.4f*Cos(x*2)));
            return -1.61f+edge*1.46f+.22f*PerlinNoise(x+22,z+12)-SmoothStep(0,3,InverseLerp(6,11,r));
        }

        static List<Renderer> Rocks(Transform parent,Material m)
        {
            var list=new List<Renderer>();
            var bed=new Shape();var bank=new Shape();var temple=new Shape();var greens=new Shape();
            Color sand=new Color(.67f,.62f,.43f), stone=new Color(.46f,.43f,.35f), marble=new Color(.73f,.68f,.53f);
            Vector3 Pt(int x,int z)=>new Vector3(x*.4f,Floor(x*.4f,z*.4f),z*.4f);
            for(int j=-30;j<30;j++) for(int k=-30;k<30;k++)
                bed.Quad(Pt(j,k),Pt(j,k+1),Pt(j+1,k+1),Pt(j+1,k),sand*Random.Range(.94f,1.02f));
            for(int j=0;j<390;j++){
                float x=Random.Range(-6f,6f),z=Random.Range(-6f,6f),s=Random.Range(.09f,.64f);
                bed.Stone(new Vector3(x,Floor(x,z),z),new Vector3(s,s*.46f,s*.84f),Color.Lerp(stone,sand,Random.value)*Random.Range(.6f,1.12f),6);
            }
            list.Add(bed.Create("01  Shingle",parent,m));
            for(int j=0;j<65;j++){
                float a=j*2*PI/65;
                if(a>1.34f && a<2.24f || a>3.29f && a<4.3f) continue;
                float r=Random.Range(5.2f,7.7f), x=Cos(a)*r,z=Sin(a)*r;
                float h=Random.Range(.25f,1.85f)*(z<0?.4f:1);
                var p=new Vector3(x,h*.5f-.56f,z);
                var size=new Vector3(Random.Range(1.45f,3.5f),h+1.25f,Random.Range(1.4f,2.9f));
                bank.Stone(p,size,stone*Random.Range(.44f,1.02f),7,a*57);
                if(h>.44f){
                    var cap=p+Vector3.up*(size.y*.5f-.05f);
                    greens.Stone(cap,new Vector3(size.x*.67f,.18f,size.z*.68f),new Color(.23f,.34f,.054f)*Random.Range(.62f,1.35f),7,a*57);
                    for(int b=0;b<22;b++){
                        var foot=cap+new Vector3(Random.Range(-.43f,.43f),.06f,Random.Range(-.31f,.31f));
                        var side=Quaternion.Euler(0,Random.value*360,0)*Vector3.right*.065f;
                        var tip=foot+new Vector3(Random.Range(-.17f,.17f),Random.Range(.14f,.48f),Random.Range(-.18f,.18f));
                        var c=new Color(.32f,.49f,.065f)*Random.Range(.44f,1.15f);
                        greens.Tri(foot-side,tip,foot+side,c);greens.Tri(foot+side,tip,foot-side,c);
                    }
                }
            }
            list.Add(bank.Create("02  Tide ledges",parent,m));
            list.Add(greens.Create("03  Moss crowns",parent,m));
            for(int k=0;k<6;k++)
                for(int j=0;j<4;j++)
                    temple.Stone(new Vector3(-5.35f+.49f*k,-.45f-k*.141f,-2.85f+j*1.03f),new Vector3(.5f,2,1),marble*Random.Range(.86f,1.08f),4,0,.012f);
            void Column(float x,float z,int segments)
            {
                var foot=new Vector3(x,-.82f,z);
                temple.Stone(foot,new Vector3(1.65f,1.82f,1.65f),stone,4,12,.015f);
                temple.Stone(foot+Vector3.up*1.08f,new Vector3(1.29f,.36f,1.29f),marble,4,12,.012f);
                for(int j=0;j<segments;j++)
                    temple.Stone(foot+Vector3.up*(1.64f+.78f*j),new Vector3(.85f,.79f,.85f),marble*Random.Range(.82f,1f),8,12,.017f);
                if(segments>3) temple.Stone(foot+Vector3.up*(1.4f+.78f*segments),new Vector3(1.26f,.32f,1.26f),marble,4,12,.01f);
            }
            Column(-4,1.75f,4);Column(-2.05f,3.55f,2);Column(3.66f,2.35f,3);
            for(int j=0;j<7;j++){
                float a=.12f+j*.23f;
                temple.Stone(new Vector3(3.7f*Cos(a),-.95f,3.7f*Sin(a)),new Vector3(.57f,1.75f+.19f*Sin(4*a),.84f),marble,4,-a*Rad2Deg,.018f);
            }
            list.Add(temple.Create("04  Tidal stair and colonnade",parent,m));
            return list;
        }

        const string CreateMenu="Tools/Diatom/Tide Pool/Create Sun Court";
        const string BakeMenu="Tools/Diatom/Tide Pool/Rebake height and sunlight";
        static string Folder(Scene scene)=>"Bakes/"+AssetDatabase.AssetPathToGUID(scene.path)+"/";

        public static bool OwnsBake(TidePool pool)=>pool.bakedBasin &&
            AssetDatabase.GetAssetPath(pool.bakedBasin)==Root+Folder(pool.gameObject.scene)+"Basin.asset";

        static TidePool FindPool(Scene scene,out int count)
        {
            TidePool result=null;
            count=0;
            foreach(var go in scene.GetRootGameObjects())
                foreach(var pool in go.GetComponentsInChildren<TidePool>())
                    if(pool.isActiveAndEnabled){result=pool;count++;}
            return result;
        }
        public static Light Sun(TidePool pool)
        {
            if(pool.bakeSun) return pool.bakeSun;
            var scene=pool.gameObject.scene;
            if(RenderSettings.sun && RenderSettings.sun.gameObject.scene==scene) return RenderSettings.sun;
            Light result=null;
            foreach(var go in scene.GetRootGameObjects())
                foreach(var light in go.GetComponentsInChildren<Light>())
                    if(light.type==LightType.Directional && light.isActiveAndEnabled)
                    {
                        if(result) return null;
                        result=light;
                    }
            return result;
        }
        public static string Check(TidePool pool)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return "请退出播放模式后烘焙。";
            var scene=SceneManager.GetActiveScene();
            if(!pool) return "请打开含 Tide Pool 的水上场景。水下场景请用 Blue Grotto → Bake sunlight。";
            if(pool.gameObject.scene!=scene || EditorSceneManager.IsPreviewScene(scene))
                return "请将水池所在场景设为活动场景，并退出预制体编辑模式。";
            if(string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(scene.path)))
                return "新场景请先另存为 Unity 场景，以便分配独立烘焙数据。";
            if(FindPool(scene,out int count)!=pool || count!=1) return "活动场景需要且只能有一个启用的 Tide Pool。";
            if(!pool.surface || pool.surface.gameObject.scene!=scene || !pool.surface.GetComponent<Renderer>())
                return "请为 Tide Pool 的 Surface 指定本场景的水面。";
            if(pool.bakeLayers.value==0) return "请至少选择一个参与烘焙的图层。";
            if(pool.fitSurface && (pool.surface.parent!=pool.transform ||
               Quaternion.Angle(pool.surface.rotation,Quaternion.identity)>.1f))
                return "自动适配需要水平、无旋转的水面，并且水面必须是水池的直接子物体。";
            var sun=Sun(pool);
            if(!sun || sun.gameObject.scene!=scene || sun.type!=LightType.Directional || !sun.isActiveAndEnabled)
                return "请在烘焙设置中指定本场景启用的方向光，或新建一个 Directional Light。";
            if(sun.transform.forward.y>=0) return "请让太阳朝下照射水池。";
            return null;
        }

        // Bake only visible opaque meshes in the requested scene, without touching gameplay physics.
        static Texture2D Capture(TidePool pool,Vector3 sun,out int meshes)
        {
            var scene=pool.gameObject.scene;
            var temp=EditorSceneManager.NewPreviewScene();
            meshes=0;
            try{
                var physics=temp.GetPhysicsScene();
                if(!physics.IsValid() || physics==Physics.defaultPhysicsScene)
                    throw new System.InvalidOperationException("无法创建独立的烘焙物理场景。");
                float top=pool.Level+1, bottom=pool.Level-7;
                foreach(var go in scene.GetRootGameObjects())
                foreach(var r in go.GetComponentsInChildren<MeshRenderer>()){
                    if((pool.bakeLayers.value & (1<<r.gameObject.layer))==0) continue;
                    if(!r.enabled || r.forceRenderingOff || r.transform==pool.surface ||
                       !r.sharedMaterial || r.sharedMaterial.renderQueue>2500 ||
                       !r.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                    top=Max(top,r.bounds.max.y+1);
                    bottom=Min(bottom,r.bounds.min.y-1);
                    var proxy=new GameObject("Bake proxy");
                    SceneManager.MoveGameObjectToScene(proxy,temp);
                    proxy.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation);
                    proxy.transform.localScale=r.transform.lossyScale;
                    proxy.AddComponent<MeshCollider>().sharedMesh=filter.sharedMesh;
                    meshes++;
                }
                if(meshes==0) return null;
                Physics.SyncTransforms();
                int n=(int)pool.mapSize;
                var center=pool.Center;
                float size=pool.Area.z;
                float shadowDistance=(top-bottom)/Max(.001f,sun.y);
                float waterY=pool.Level;
                int hits=0;
                var data=new Color[n*n];
                for(int j=0;j<n;j++) {
                    if(j%64==0 && EditorUtility.DisplayCancelableProgressBar("水池烘焙","采样高度和日照",(float)j/n))
                        throw new System.OperationCanceledException();
                    for(int i=0;i<n;i++){
                    var from=new Vector3(center.x+((i+.5f)/n-.5f)*size,top,center.y+((j+.5f)/n-.5f)*size);
                    float y=bottom, light=1;
                    if(physics.Raycast(from,Vector3.down,out var hit,top-bottom,~0,QueryTriggerInteraction.Ignore)){
                        // A ceiling over open water casts shade but isn't the bed.
                        // Probe from the water side so a solid bank keeps its top.
                        if(hit.point.y>waterY){
                            var water=new Vector3(from.x,waterY,from.z);
                            if(physics.Raycast(water,Vector3.up,out _,top-waterY,~0,QueryTriggerInteraction.Ignore)){
                                if(!physics.Raycast(water,Vector3.down,out hit,waterY-bottom,~0,QueryTriggerInteraction.Ignore)){
                                    light=physics.Raycast(water,sun,out _,shadowDistance,~0,QueryTriggerInteraction.Ignore)?.08f:1f;
                                    data[j*n+i]=new Color(bottom,light,0,1);
                                    hits++;
                                    continue;
                                }
                            }
                        }
                        hits++;
                        y=hit.point.y;
                        if(physics.Raycast(hit.point+Vector3.up*.025f,sun,out _,shadowDistance,~0,QueryTriggerInteraction.Ignore)) light=.08f;
                    }
                    data[j*n+i]=new Color(y,light,0,1);
                    }
                }
                if(hits==0) return null;
                var tex=new Texture2D(n,n,TextureFormat.RGHalf,true,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                tex.SetPixels(data); tex.Apply(true);
                return tex;
            }
            finally{EditorSceneManager.ClosePreviewScene(temp);}
        }

        [MenuItem(BakeMenu)]
        public static void Bake()
        {
            var scene=SceneManager.GetActiveScene();
            var pool=FindPool(scene,out _);
            var reason=Check(pool);
            if(reason!=null){EditorUtility.DisplayDialog("水池烘焙",reason,"知道了");return;}
            try{
                EditorUtility.DisplayProgressBar("水池烘焙",scene.name+" · 采样高度和日照",.25f);
                var sun=-Sun(pool).transform.forward;
                var tex=Capture(pool,sun,out var count);
                if(!tex){Debug.LogWarning("烘焙范围内没有可见的不透明网格，已保留原数据。",pool);return;}
                var folder=Folder(scene);
                if(!AssetDatabase.IsValidFolder(Root+"Bakes")) AssetDatabase.CreateFolder(Root.TrimEnd('/'),"Bakes");
                if(!AssetDatabase.IsValidFolder((Root+folder).TrimEnd('/')))
                    AssetDatabase.CreateFolder(Root+"Bakes",AssetDatabase.AssetPathToGUID(scene.path));
                var basin=Save(tex,folder+"Basin.asset");
                var sky=Sky(sun,folder);
                AssetDatabase.SaveAssetIfDirty(basin);
                AssetDatabase.SaveAssetIfDirty(sky);
                var current=RenderSettings.skybox;
                if(current && current.shader.name=="Skybox/Cubemap" &&
                    (AssetDatabase.GetAssetPath(current)==Root+"Noon.mat" ||
                     AssetDatabase.GetAssetPath(current).StartsWith(Root+"Bakes/"))){
                    var local=new Material(current){name="Noon"};
                    local.SetTexture("_Tex",sky);
                    RenderSettings.skybox=Save(local,folder+"Noon.mat");
                    AssetDatabase.SaveAssetIfDirty(RenderSettings.skybox);
                }
                pool.bakedBasin=basin; pool.bakedSky=sky;
                pool.bakedArea=pool.Area;
                pool.bakedDirection=sun;
                pool.bakedLayers=pool.bakeLayers.value;
                var receivers=new List<Renderer>{pool.surface.GetComponent<Renderer>()};
                foreach(var go in scene.GetRootGameObjects())
                foreach(var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    if(r.sharedMaterial && r.sharedMaterial.shader.name=="Diatom/Sunlit limestone")
                        receivers.Add(r);
                var included=new HashSet<Renderer>(receivers);
                if(pool.receivers!=null)
                    foreach(var r in pool.receivers)
                        if(r && r.gameObject.scene==scene && included.Add(r)) receivers.Add(r);
                pool.receivers=receivers.ToArray();
                EditorUtility.SetDirty(pool);
                PrefabUtility.RecordPrefabInstancePropertyModifications(pool);
                EditorSceneManager.MarkSceneDirty(scene);
                pool.Apply();
                SceneView.RepaintAll();
                Debug.Log($"已烘焙 {scene.name}，采样 {count} 个网格。请保存场景。数据目录 {Root}{folder}",pool);
            }
            catch(System.OperationCanceledException){Debug.Log("烘焙已取消，原数据未更改。",pool);}
            finally{EditorUtility.ClearProgressBar();}
        }

        [MenuItem(CreateMenu,true)]
        static bool CanCreate()=>!System.IO.File.Exists(ScenePath) && SceneManager.sceneCount==1 &&
            !SceneManager.GetActiveScene().isDirty && !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(CreateMenu)]
        public static void Create()
        {
            if(!CanCreate()) {Debug.Log("水池已存在或场景正在编辑。已有水池请使用 Tide Pool 组件的重新烘焙按钮。");return;}
            var normal=Import("Normal 2",true);var lace=Import("Caustic 1",false);
            var cube=Sky(L);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var sky=new Material(Shader.Find("Skybox/Cubemap"));
            sky.SetTexture("_Tex",cube);
            RenderSettings.skybox=Save(sky,"Noon.mat");
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.59f,.82f,.95f);
            RenderSettings.ambientEquatorColor=new Color(.47f,.62f,.65f);
            RenderSettings.ambientGroundColor=new Color(.22f,.28f,.29f);
            var sun=new GameObject("Sun  |  warm noon").AddComponent<Light>();
            sun.type=LightType.Directional;sun.transform.rotation=Quaternion.LookRotation(-L);
            sun.color=new Color(1,.944f,.823f);sun.intensity=1.95f;sun.shadows=LightShadows.Hard;
            RenderSettings.sun=sun;
            var ground=new Material(Shader.Find("Diatom/Sunlit limestone"));
            ground.SetTexture("_Sky",cube);
            ground.SetTexture("_StainMap",Import("TideStain",false));
            var water=new Material(Shader.Find("Diatom/Tidal shallows"));
            water.SetTexture("_LightLace",lace);
            water.SetTexture("_Ripples",normal);water.SetTexture("_Sky",cube);
            water.SetTexture("_FoamMap",Import("Foam 1",false));
            var tide=new GameObject("Sun Court").AddComponent<TidePool>();
            var state=Random.state;
            Random.InitState(853);
            List<Renderer> receivers;
            try {receivers=Rocks(tide.transform,Save(ground,"Limestone.mat"));}
            finally {Random.state=state;}
            var surface=GameObject.CreatePrimitive(PrimitiveType.Plane);
            surface.name="05  Shallows";
            Object.DestroyImmediate(surface.GetComponent<Collider>());
            surface.transform.SetParent(tide.transform);
            surface.transform.localScale=new Vector3(20,1,20);
            var wr=surface.GetComponent<Renderer>();wr.sharedMaterial=Save(water,"Lagoon.mat");
            wr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            receivers.Add(wr);tide.receivers=receivers.ToArray();tide.surface=surface.transform;tide.Apply();
            var cam=new GameObject("Main Camera",typeof(AudioListener)).AddComponent<Camera>();
            cam.tag="MainCamera";cam.clearFlags=CameraClearFlags.Skybox;
            cam.transform.position=new Vector3(2.7f,3.22f,-6.15f);
            cam.transform.LookAt(new Vector3(-.25f,.56f,.64f));
            cam.fieldOfView=52;cam.nearClipPlane=.045f;cam.farClipPlane=145;
            if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new System.Exception("Could not save SunCourt");
            Bake();
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject=tide.gameObject;
            if(SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.LookAt(cam.transform.position+cam.transform.forward*7,cam.transform.rotation,5,false,true);
        }
    }
}
