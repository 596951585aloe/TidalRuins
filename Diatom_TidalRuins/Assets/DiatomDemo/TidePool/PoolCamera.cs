using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Diatom.Tides
{
    public sealed partial class TidePool
    {
        public enum ReflectionMode { Sky, ScreenSpace, Planar }
        [Tooltip("用相机深度检测动态不透明物体的接触线")]
        public bool depthContacts=true;
        public Vector2 foamInlet=new Vector2(-3.4f,-1.45f);
        public Vector2 foamOutlet=new Vector2(1.3f,4.9f);
        [Range(0,.14f)] public float refraction=.065f;
        public ReflectionMode reflections;
        [Range(0,1)] public float reflectionMix=.8f;

        UniversalAdditionalCameraData current;
        CameraOverrideOption oldDepth,oldColor;
        Vector4 screenOptions;
        Camera mirror;
        RenderTexture reflection;
        Camera source;

        void BeginView(ScriptableRenderContext context,Camera cam)
        {
            if(!surface || cam==mirror) return;
            bool game=cam.cameraType==CameraType.Game && cam.gameObject.scene==gameObject.scene;
            bool scene=cam.cameraType==CameraType.SceneView;
            bool trace=game && reflections==ReflectionMode.ScreenSpace;
            bool planar=game && cam==source && reflection && reflections==ReflectionMode.Planar && !cam.stereoEnabled;
            bool color=game && (refraction>0 || trace);
            bool depth=game && (depthContacts || color || caustics>0);
            if(depth){
                current=cam.GetUniversalAdditionalCameraData();
                oldDepth=current.requiresDepthOption;
                oldColor=current.requiresColorOption;
                current.requiresDepthOption=CameraOverrideOption.On;
                if(color) current.requiresColorOption=CameraOverrideOption.On;
            }
            // 2 requests the depth hit for caustics only, keeping baked contacts.
            screenOptions=new Vector4((game||scene) ? (depthContacts ? 1 : caustics>0 ? 2 : 0) : 0,
                color?refraction:0,planar?2:trace?1:0,reflectionMix);
            // Only the water pass needs camera-specific state.
            var water=surface.GetComponent<Renderer>();
            if(water){
                block ??= new MaterialPropertyBlock();
                water.GetPropertyBlock(block);
                block.SetVector("_ScreenOptions",screenOptions);
                if(planar) block.SetTexture("_PoolMirror",reflection);
                water.SetPropertyBlock(block);
            }
        }

        void EndView(ScriptableRenderContext context,Camera cam)
        {
            if(cam==mirror) return;
            if(current && current.gameObject==cam.gameObject) RestoreCamera();
            screenOptions=default;
        }

        void RestoreCamera()
        {
            if(current){
                current.requiresDepthOption=oldDepth;
                current.requiresColorOption=oldColor;
                current=null;
            }
        }

        // Optional mono preview only. Render outside the SRP camera callbacks.
        void LateUpdate()
        {
            if(!Application.isPlaying) return;
            var cam=reflections==ReflectionMode.Planar ? Camera.main:null;
            if(!cam || cam.stereoEnabled || !surface || cam.transform.position.y<=Level){
                ReleaseMirror();return;
            }
            if(!mirror){
                var go=new GameObject("Tide Pool mirror"){hideFlags=HideFlags.HideAndDontSave};
                mirror=go.AddComponent<Camera>();
                var data=mirror.GetUniversalAdditionalCameraData();
                data.requiresColorOption=CameraOverrideOption.Off;
                data.requiresDepthOption=CameraOverrideOption.Off;
                data.allowXRRendering=false;
                data.renderPostProcessing=false;
                data.renderShadows=false;
            }
            int w=Mathf.Clamp(cam.pixelWidth/2,128,1024);
            int h=Mathf.Clamp(Mathf.RoundToInt(w/cam.aspect),64,1024);
            if(!reflection || reflection.width!=w || reflection.height!=h){
                if(reflection){reflection.Release();Destroy(reflection);}
                reflection=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){
                    name="Sun Court planar",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
                reflection.Create();
            }
            mirror.CopyFrom(cam);
            mirror.enabled=false;
            mirror.cameraType=CameraType.Reflection;
            mirror.useOcclusionCulling=false;
            // XR is disabled on the URP camera data, not Camera.stereoTargetEye.
            mirror.targetTexture=null;
            var flip=Matrix4x4.identity; flip.m11=-1;flip.m13=2*Level;
            mirror.transform.position=flip.MultiplyPoint(cam.transform.position);
            mirror.transform.rotation=Quaternion.LookRotation(flip.MultiplyVector(cam.transform.forward),flip.MultiplyVector(cam.transform.up));
            var view=cam.worldToCameraMatrix*flip;
            mirror.worldToCameraMatrix=view;
            var point=view.MultiplyPoint(Vector3.up*(Level+.012f));
            var n=view.MultiplyVector(Vector3.up);
            mirror.projectionMatrix=cam.CalculateObliqueMatrix(new Vector4(n.x,n.y,n.z,-Vector3.Dot(n,point)));
            bool old=GL.invertCulling;
            var water=surface.GetComponent<Renderer>();
            bool hidden=water.forceRenderingOff;
            try{
                water.forceRenderingOff=true;
                GL.invertCulling=!old;
                RenderPipeline.SubmitRenderRequest(mirror,new UniversalRenderPipeline.SingleCameraRequest{destination=reflection});
                source=cam;
            }
            finally {GL.invertCulling=old; water.forceRenderingOff=hidden;}
        }

        void ReleaseMirror()
        {
            source=null;
            if(reflection){
                reflection.Release();
                if(Application.isPlaying) Destroy(reflection); else DestroyImmediate(reflection);
                reflection=null;
            }
            if(mirror){
                if(Application.isPlaying) Destroy(mirror.gameObject); else DestroyImmediate(mirror.gameObject);
                mirror=null;
            }
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=BeginView;
            RenderPipelineManager.endCameraRendering-=EndView;
            if(wetOwner==this){ Shader.SetGlobalVector("_DiatomWetArea",Vector4.zero); wetOwner=null; }
            RestoreCamera();
            ReleaseMirror();
        }
    }
}
