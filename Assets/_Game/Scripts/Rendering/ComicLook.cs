using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace SantaHeist
{
    /// Komiksowy wygląd: czarny kontur wokół wszystkiego + cieniowanie w progach.
    /// Wystarczy jeden komponent w scenie (generator dokłada go do GameManagera).
    /// Działa też w edytorze (Scene view), bez zmian w ustawieniach URP.
    [ExecuteAlways]
    public class ComicLook : MonoBehaviour
    {
        public Shader shader;

        [Header("Kontur")]
        public Color outlineColor = Color.black;
        [Range(0.5f, 4f)] public float thickness = 1.2f;
        [Tooltip("Czułość na różnicę odległości (mniej = więcej linii)")]
        [Range(0.01f, 1f)] public float depthThreshold = 0.12f;
        [Tooltip("Czułość na załamania powierzchni (mniej = więcej linii)")]
        [Range(0.05f, 2f)] public float normalThreshold = 0.6f;
        [Tooltip("Od tej odległości (m) kontur zanika")]
        public float fadeDistance = 25f;

        [Header("Cieniowanie")]
        [Range(2, 10)] public int bands = 5;
        [Range(0f, 1f)] public float bandStrength = 0.6f;
        [Range(0f, 2f)] public float saturation = 1.2f;

        Material material;
        ComicPass pass;

        static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
        static readonly int DepthThresholdId = Shader.PropertyToID("_DepthThreshold");
        static readonly int NormalThresholdId = Shader.PropertyToID("_NormalThreshold");
        static readonly int FadeDistanceId = Shader.PropertyToID("_FadeDistance");
        static readonly int BandsId = Shader.PropertyToID("_Bands");
        static readonly int BandStrengthId = Shader.PropertyToID("_BandStrength");
        static readonly int SaturationId = Shader.PropertyToID("_Saturation");

        void OnEnable()
        {
            if (shader == null) shader = Shader.Find("Hidden/SantaHeist/ComicLook");
            if (shader == null) return;
            material = CoreUtils.CreateEngineMaterial(shader);
            pass = new ComicPass(material);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            CoreUtils.Destroy(material);
            material = null;
            pass = null;
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (pass == null || (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView)) return;
            if (cam.cameraType == CameraType.Game && GameManager.I != null && GameManager.I.State == GameState.Cutscene) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null || data.renderType == CameraRenderType.Overlay) return;

            material.SetColor(OutlineColorId, outlineColor);
            material.SetFloat(ThicknessId, thickness);
            material.SetFloat(DepthThresholdId, depthThreshold);
            material.SetFloat(NormalThresholdId, normalThreshold);
            material.SetFloat(FadeDistanceId, Mathf.Max(1f, fadeDistance));
            material.SetFloat(BandsId, bands);
            material.SetFloat(BandStrengthId, bandStrength);
            material.SetFloat(SaturationId, saturation);

            data.scriptableRenderer.EnqueuePass(pass);
        }

        class ComicPass : ScriptableRenderPass
        {
            readonly Material material;

            class PassData
            {
                public TextureHandle source;
                public Material material;
            }

            class CopyPassData
            {
                public TextureHandle source;
            }

            public ComicPass(Material material)
            {
                this.material = material;
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;

                var source = resources.activeColorTexture;
                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "_ComicLookTemp";
                desc.clearBuffer = false;
                var temp = renderGraph.CreateTexture(desc);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Comic Look", out var data))
                {
                    data.source = source;
                    data.material = material;
                    builder.UseTexture(source);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(temp, 0);
                    builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                        Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, 0));
                }

                // Zapisz wynik z powrotem do oryginalnego source zamiast podmieniać resources.cameraColor,
                // dzięki czemu Overlay Camera (np. LetterViewModel) na macOS/Metal nie traci konturu.
                using (var builder = renderGraph.AddRasterRenderPass<CopyPassData>("Comic Look CopyBack", out var data))
                {
                    data.source = temp;
                    builder.UseTexture(temp);
                    builder.SetRenderAttachment(source, 0);
                    builder.SetRenderFunc((CopyPassData d, RasterGraphContext ctx) =>
                        Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1, 1, 0, 0), 0f, false));
                }
            }
        }
    }
}
