using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Diatom.MaterialLab
{
    // Only the comparison camera opts into this effect. No renderer asset changes.
    [ExecuteAlways, RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class SpecimenBloom : MonoBehaviour
    {
        public Shader shader;
#if UNITY_EDITOR
        [Tooltip("Preview bloom in Scene view while this scene is active.")]
        public bool previewInSceneView = true;
        void Reset() => shader = Shader.Find("Hidden/Diatom/SpecimenBloom");
#endif
        [Range(0.05f, 0.95f)] public float threshold = 0.36f;
        [Range(0, 1)] public float intensity = 0.32f;
        Camera target;
        Material material;
        BloomPass pass;

        void OnEnable()
        {
            target = GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            CoreUtils.Destroy(material);
            pass = null;
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (!shader || intensity <= 0 || !UniversalRenderPipeline.asset) return;
            bool preview = false;
#if UNITY_EDITOR
            preview = previewInSceneView && camera.cameraType == CameraType.SceneView &&
                      gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene();
#endif
            if (target != camera && !preview) return;
            if (!material || material.shader != shader)
            {
                CoreUtils.Destroy(material);
                material = CoreUtils.CreateEngineMaterial(shader);
                pass = new BloomPass(material);
            }
            material.SetFloat("_Threshold", threshold);
            material.SetFloat("_Intensity", intensity);
            var renderer = camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                ? data.scriptableRenderer : UniversalRenderPipeline.asset.scriptableRenderer;
            renderer?.EnqueuePass(pass);
        }

        sealed class BloomPass : ScriptableRenderPass
        {
            readonly Material effect;

            public BloomPass(Material effect)
            {
                this.effect = effect;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            sealed class Data
            {
                public Material effect;
                public TextureHandle input;
                public int index;
            }

            void Draw(RenderGraph graph, TextureHandle source, TextureHandle dest, int index)
            {
                using var builder = graph.AddRasterRenderPass<Data>(
                    index == 0 ? "Specimen highlights" : "Specimen bloom", out var data);
                data.effect = effect;
                data.input = source;
                data.index = index;
                builder.UseTexture(source, AccessFlags.Read);
                builder.SetRenderAttachment(dest, 0, index == 0 ? AccessFlags.WriteAll : AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, d.input, new Vector4(1,1,0,0), d.effect, d.index));
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                var color = resources.activeColorTexture;
                var desc = graph.GetTextureDesc(color);
                desc.width = Mathf.Max(1, desc.width / 4);
                desc.height = Mathf.Max(1, desc.height / 4);
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                desc.filterMode = FilterMode.Bilinear;
                desc.clearBuffer = false;
                desc.name = "Specimen highlights";
                var highlights = graph.CreateTexture(desc);
                Draw(graph, color, highlights, 0);
                Draw(graph, highlights, color, 1);
            }
        }
    }
}
