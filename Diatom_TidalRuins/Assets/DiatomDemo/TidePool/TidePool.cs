using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace Diatom.Tides
{
    [ExecuteAlways]
    public sealed partial class TidePool : MonoBehaviour
    {
        public Transform surface;
        public Renderer[] receivers;
        [HideInInspector] public Texture2D bakedBasin;
        [HideInInspector] public Cubemap bakedSky;
        public enum MapSize { Low512=512, Medium1024=1024, High2048=2048 }
        public MapSize mapSize=MapSize.Low512;
        public LayerMask bakeLayers=~0;
        public Light bakeSun;
        [Min(.5f)] public float bakeSize=24;
        public Vector2 bakeOffset;
        public bool fitSurface;
        [HideInInspector] public Vector4 bakedArea;
        [HideInInspector] public Vector3 bakedDirection;
        [HideInInspector] public int bakedLayers;
        public float waterLevel = .04f;
        public enum StartMode { [InspectorName("使用保存的水位")] Saved, [InspectorName("高潮")] High, [InspectorName("低潮")] Low }
        public StartMode startMode;
        public float LevelOrigin => fitSurface ? transform.position.y : 0f;
        public float LowLevel => LevelOrigin + Mathf.Min(triggerLimits.x, triggerLimits.y);
        public float HighLevel => LevelOrigin + Mathf.Max(triggerLimits.x, triggerLimits.y);
        public float InitialLevel => startMode == StartMode.High ? HighLevel :
            startMode == StartMode.Low ? LowLevel : LevelOrigin + waterLevel;

        // Keep gameplay motion out of the authored level, including on restart.
        [System.NonSerialized] internal MonoBehaviour tideController;
        [System.NonSerialized] internal float gameplayLevel;
        bool Controlled => Application.IsPlaying(gameObject) && tideController && tideController.isActiveAndEnabled;
        public float Level => Controlled ? gameplayLevel : LevelOrigin + waterLevel;
        public Vector2 Center=>new Vector2(transform.position.x,transform.position.z)+bakeOffset;
        public Vector4 Area=>new Vector4(Center.x,Center.y,Mathf.Max(.5f,bakeSize),(int)mapSize);
        void OnDrawGizmosSelected()
        {
            Gizmos.color=new Color(.05f,.95f,1);
            Gizmos.DrawWireCube(new Vector3(Center.x,Level,Center.y),new Vector3(bakeSize,.02f,bakeSize));
        }
        public bool cycle;
        public bool trackHead=true;
        public bool triggerTide=true;
        [Min(.01f)] public float triggerSpeed=.18f;
        public Vector2 triggerLimits=new Vector2(-1.1f,.65f);
        public bool measureTide=true;
        [Min(5)] public float period = 65;
        public Vector2 limits = new Vector2(-.72f,.38f);
        [Range(.3f,2)] public float waterDensity= .88f;
        [Range(.25f,3)] public float waveScale=1.18f;
        [Range(0,3)] public float waveSpeed=.82f;
        [Range(.1f,3)] public float causticScale=1;
        [Range(0,3)] public float causticSpeed=1;
        [Tooltip("调到零时关闭额外的红蓝采样")]
        [Range(0,1)] public float dispersion=.74f;
        [Tooltip("红、蓝相对绿色的单侧偏移，按投影光纹的千分比计算")]
        [Range(0,30)] public float dispersionWidth=9;
        [Range(0,360)] public float dispersionAngle=32;
        [Tooltip("仅补充阴影中的间接光纹，不抬亮整个阴影")]
        [Range(0,1)] public float shadowCaustics=.32f;
        [Range(0,2)] public float skyStrength=1.12f;
        [Range(1,9)] public float fresnelPower=4.5f;
        public Color sunTint=new Color(1,.978f,.9f);
        [Range(0,4)] public float sunGlitter=1.55f;
        [Range(0,1)] public float glintSize=.39f;
        [Range(0,1)] public float glintHardness=.62f;
        [Range(0,1)] public float glintSpread=.45f;
        public Color shadeColor=new Color(.025f,.38f,.39f);
        [Range(0,1)] public float shadeClarity=.42f;
        [Range(0,1)] public float shadeReflection=.31f;
        [Range(.35f,3)] public float shadeSoftness=1.4f;
        public Color rockShade=new Color(.62f,.92f,.98f);
        public Color foamTint=new Color(.93f,1,.97f);
        [Range(.01f,.35f)] public float foamWidth=.13f;
        [Range(0,1)] public float foamDissolve=.52f;
        [Range(.02f,.6f)] public float foamSoftness=.22f;
        [Range(.1f,3)] public float foamScale=.66f;
        [Range(0,3)] public float foamSpeed=.85f;
        [Range(0,1)] public float flecks=.36f;
        [Range(0,2)] public float bubbles=1;
        [Range(.1f,4)] public float foamRadius=1.55f;
        public Vector3 extinction = new Vector3(1.55f,.43f,.51f);
        [ColorUsage(false)] public Color deep = new Color(.018f,.59f,.53f);
        [Range(0,.25f)] public float ripple = .073f;
        [Range(0,2)] public float caustics = .8f;
        [Range(0,1)] public float foam = .42f;
        [Range(.02f,1.5f)] public float wetBand = .28f;
        [Min(0)] public float fadeStart=.52f;
        [Min(.05f)] public float fadeDistance=1.8f;
        [Range(0,1)] public float fadeAmount=1;
        public Color abyss=new Color(.018f,.175f,.35f);
        [Min(0)] public float objectFadeStart=1f;
        [Min(.05f)] public float objectFadeEnd=6f;
        [Range(0,1)] public float objectFadeStrength=1f;
        [Range(0,1)] public float wetStrength=.85f;
        [Range(0,1)] public float wetBreakup=.76f;
        [Range(.1f,4)] public float wetScale=.86f;
        public Color wetTint=new Color(.72f,.55f,.40f);
        public Color waterlineTint=new Color(.52f,.63f,.28f);
        [Range(0,1)] public float waterlineGrowth=.58f;
        [Range(0,1)] public float foamWisps=.32f;
        [Tooltip("世界坐标 XZ")]
        public Vector2 impactPoint;
        Vector4 impact = new Vector4(0,0,0,0);
        MaterialPropertyBlock block;
        float phase;
        [ContextMenu("Test ripple (Play Mode)")]
        void TestRipple() => Disturb(new Vector3(impactPoint.x,0,impactPoint.y));
        public void Disturb(Vector3 position, float strength = 1)
        {
            if (Application.isPlaying)
                impact = new Vector4(position.x,position.z,Time.time,Mathf.Clamp01(strength));
        }

        // Shared by materials using the Tidal Wetness subgraph, including non-receivers.
        static TidePool wetOwner;
        void PublishWetness()
        {
            if(!isActiveAndEnabled || gameObject.scene!=UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
            wetOwner=this;
            Shader.SetGlobalVector("_DiatomWetArea",new Vector4(Center.x,Center.y,Area.z*.5f,Level));
            Shader.SetGlobalVector("_DiatomWetParams",new Vector4(wetBand,wetStrength,wetBreakup,wetScale));
            Shader.SetGlobalColor("_DiatomWetTint",wetTint);
            Shader.SetGlobalVector("_DiatomGrowth",new Vector4(waterlineTint.r,waterlineTint.g,waterlineTint.b,waterlineGrowth));
        }

        public void Apply()
        {
            if (!surface || receivers == null) return;
            PublishWetness();
            var p = surface.position;
            if(fitSurface && surface.parent==transform)
            {
                var desired=new Vector3(Center.x,Level,Center.y);
                if((p-desired).sqrMagnitude>1e-10f) surface.position=desired;
                if(surface.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh)
                {
                    var bounds=f.sharedMesh.bounds.size;
                    var scale=transform.lossyScale;
                    Vector3 size=new Vector3(Area.z/Mathf.Max(.001f,Mathf.Abs(bounds.x*scale.x)),1,
                        Area.z/Mathf.Max(.001f,Mathf.Abs(bounds.z*scale.z)));
                    if(surface.localScale!=size) surface.localScale=size;
                }
            }
            else if(p.y!=Level) surface.position=new Vector3(p.x,Level,p.z);
            block ??= new MaterialPropertyBlock();
            block.Clear();
            if(bakedBasin) block.SetTexture("_Basin",bakedBasin);
            if(bakedSky) block.SetTexture("_Sky",bakedSky);
            var map=bakedBasin && bakedArea.z>0 ? bakedArea : new Vector4(0,0,24,512);
            if(!bakedBasin && fitSurface) map.w=-1;
            block.SetVector("_BasinArea",map);
            block.SetVector("_Tide",new Vector4(Level,ripple,caustics,foam));
            block.SetVector("_Extinction",new Vector4(extinction.x,extinction.y,extinction.z,wetBand));
            block.SetColor("_Deep",deep);
            block.SetColor("_Abyss",abyss);
            block.SetVector("_DepthFade",new Vector4(fadeStart,1f/Mathf.Max(.05f,fadeDistance),fadeAmount,foamWisps));
            float start=Mathf.Max(0,objectFadeStart);
            block.SetVector("_Submersion",new Vector4(start,1f/Mathf.Max(.05f,objectFadeEnd-start),objectFadeStrength,0));
            block.SetVector("_Stain",new Vector4(wetStrength,wetBreakup,wetScale,waterlineGrowth));
            block.SetColor("_WetTint",wetTint);
            block.SetColor("_GrowthTint",waterlineTint);
            block.SetColor("_ShadeTint",shadeColor);
            block.SetColor("_RockShade",rockShade);
            block.SetColor("_SunTint",sunTint);
            block.SetColor("_FoamTint",foamTint);
            block.SetVector("_Glitter",new Vector4(sunGlitter,glintSize,glintHardness,glintSpread));
            block.SetVector("_Shade",new Vector4(shadeClarity,shadeReflection,shadeSoftness,waterDensity));
            block.SetVector("_Waves",new Vector4(waveScale,waveSpeed,skyStrength,fresnelPower));
            block.SetVector("_Lace",new Vector4(causticScale,causticSpeed,foamSpeed,foamRadius));
            float angle=dispersionAngle*Mathf.Deg2Rad;
            float shift=dispersionWidth*.001f;
            block.SetVector("_Prism",new Vector4(Mathf.Cos(angle)*shift,Mathf.Sin(angle)*shift,
                shift>0 ? dispersion : 0,shadowCaustics));
            block.SetVector("_Edge",new Vector4(foamWidth,foamDissolve,foamSoftness,foamScale));
            block.SetVector("_Specks",new Vector4(flecks,bubbles,0,0));
            block.SetVector("_Impact",impact);
            block.SetVector("_FoamZones",new Vector4(foamInlet.x,foamInlet.y,foamOutlet.x,foamOutlet.y));
            block.SetVector("_ScreenOptions",screenOptions);
            // The render callback binds the optional mirror for this camera only.
            foreach (var r in receivers) if(r) r.SetPropertyBlock(block);
            if(surface.TryGetComponent<Renderer>(out var water) && System.Array.IndexOf(receivers,water)<0)
                water.SetPropertyBlock(block);
            // Duplicated ledges share the material but do not inherit the renderer list.
            if (refreshChildren || !Application.isPlaying && transform.childCount!=childCount)
            {
                childCount=transform.childCount;
                GetComponentsInChildren(true, childMeshes);
                refreshChildren=false;
            }
            foreach(var r in childMeshes)
                if(r && System.Array.IndexOf(receivers,r)<0 && r.sharedMaterial &&
                   r.sharedMaterial.shader.name=="Diatom/Sunlit limestone") r.SetPropertyBlock(block);
        }
        readonly System.Collections.Generic.List<MeshRenderer> childMeshes=new();
        int childCount;
        bool refreshChildren=true;
        void OnTransformChildrenChanged(){ refreshChildren=true; dirty=true; }
        void OnEnable()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=BeginView;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=EndView;
            impact.w=0; wasActive=false; lastMotion=0; triggerHeld=false;
            viewConfigured=false;
            idleFrames.Reset(); ebbFrames.Reset(); riseFrames.Reset();
            Apply();
        }
        // Sample the preceding frame, so a blocked trigger at the limit is not motion.
        public sealed class FrameWindow
        {
            readonly float[] samples=new float[360];
            int index, count;
            public void Reset() { index=count=0; }
            public void Add(float dt)
            {
                samples[index]=dt*1000f;
                index=(index+1)%samples.Length;
                count=Mathf.Min(samples.Length,count+1);
            }
            public override string ToString()
            {
                if(count==0) return "no samples";
                var sorted=new float[count];
                System.Array.Copy(samples,sorted,count);
                System.Array.Sort(sorted);
                float sum=0;
                foreach(float t in sorted) sum+=t;
                return $"n={count} avg={sum/count:F2}ms p95={sorted[Mathf.CeilToInt(count*.95f)-1]:F2}ms max={sorted[count-1]:F2}ms";
            }
        }
        readonly FrameWindow idleFrames=new(), ebbFrames=new(), riseFrames=new();
        public string TideStats => $"idle {idleFrames} | down {ebbFrames} | up {riseFrames}";
        int lastMotion;
        bool triggerHeld;
        static bool Pressed(XRNode node)
        {
            var device=InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && ((device.TryGetFeatureValue(CommonUsages.trigger,out float value) && value>.55f)
                || (device.TryGetFeatureValue(CommonUsages.triggerButton,out bool pressed) && pressed));
        }
        void ManualTide(bool down,bool up,float dt)
        {
            if(down==up) return;
            float target=down ? Mathf.Min(triggerLimits.x,triggerLimits.y) : Mathf.Max(triggerLimits.x,triggerLimits.y);
            if(down ? waterLevel<=target : waterLevel>=target) return;
            waterLevel=Mathf.MoveTowards(waterLevel,target,Mathf.Max(.01f,triggerSpeed)*Mathf.Min(dt,.1f));
        }
        bool viewConfigured;
        void ConfigureHeadTracking()
        {
            // Wait for a real pose. Link can start with a sleeping headset at (0,0,0).
            var head=InputSystem.GetDevice<XRHMD>();
            if(head==null || (head.trackingState.ReadValue() & 3)!=3) return;
            var cam=Camera.main;
            if(!cam || cam.gameObject.scene!=gameObject.scene) return;
            var eye=cam.transform;
            viewConfigured=true;
            // A parented camera belongs to an existing rig. Never double-drive it.
            if(eye.parent || cam.GetComponent<TrackedPoseDriver>() ||
               cam.GetComponent("UnityEngine.SpatialTracking.TrackedPoseDriver")) return;

            // Keep the authored viewpoint, removing the desktop camera's pitch and
            // compensating the initial tracking-space offset (including floor height).
            var yaw=Quaternion.Euler(0,eye.eulerAngles.y,0);
            var offset=head.centerEyePosition.ReadValue();
            var origin=new GameObject("Sun Court XR Origin");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(origin,gameObject.scene);
            origin.transform.SetPositionAndRotation(eye.position-yaw*offset,yaw);
            eye.SetParent(origin.transform,false);
            eye.SetLocalPositionAndRotation(offset,head.centerEyeRotation.ReadValue());

            var driver=cam.gameObject.AddComponent<TrackedPoseDriver>();
            driver.positionInput=new InputActionProperty(new InputAction("Head position",
                binding:"<XRHMD>/centerEyePosition",expectedControlType:"Vector3"));
            driver.rotationInput=new InputActionProperty(new InputAction("Head rotation",
                binding:"<XRHMD>/centerEyeRotation",expectedControlType:"Quaternion"));
            driver.trackingStateInput=new InputActionProperty(new InputAction("Head tracking",
                binding:"<XRHMD>/trackingState",expectedControlType:"Integer"));
            driver.updateType=TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        }
        float appliedHeight;
        void Update()
        {
            if(Application.isPlaying && !Controlled && trackHead && !viewConfigured && XRSettings.isDeviceActive)
                ConfigureHeadTracking();
            if(Application.isPlaying && !Controlled && triggerTide && !cycle)
            {
                float dt=Time.unscaledDeltaTime;
                if(measureTide && Time.timeSinceLevelLoad>2f && dt>0)
                    (lastMotion<0 ? ebbFrames : lastMotion>0 ? riseFrames : idleFrames).Add(dt);
                bool down=Pressed(XRNode.RightHand), up=Pressed(XRNode.LeftHand);
                float before=waterLevel;
                ManualTide(down,up,dt);
                lastMotion=waterLevel<before ? -1 : waterLevel>before ? 1 : 0;
                if(measureTide && triggerHeld && !down && !up) Debug.Log("[Tide] "+TideStats,this);
                triggerHeld=down || up;
            }
            else { lastMotion=0; triggerHeld=false; }
            if (Application.isPlaying && !Controlled && cycle)
            {
                if (!wasActive)
                    phase = Mathf.Acos(Mathf.InverseLerp(limits.x,limits.y,waterLevel)*2-1)/(2*Mathf.PI);
                phase += Time.deltaTime / Mathf.Max(5,period);
                waterLevel = Mathf.Lerp(limits.x,limits.y,.5f+.5f*Mathf.Cos(phase*2*Mathf.PI));
            }
            if (Application.isPlaying && impact.w>0 && Time.time-impact.z>4) impact.w=0;
            if (!Application.isPlaying || cycle || impact.w>0 || wasActive || dirty || appliedHeight!=Level) Apply();
            appliedHeight=Level;
            dirty=impact.w>0;
            wasActive=cycle && !Controlled;
        }
        bool wasActive;
        bool dirty;
        void OnValidate() { dirty=true; }
    }
}
