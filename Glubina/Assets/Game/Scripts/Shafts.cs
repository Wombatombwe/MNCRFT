using Glubina.Core;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Glubina
{
    /// <summary>Rays of the sun and the moon that hang in the air between shadows. Gathered at half size and laid over the picture.</summary>
    sealed class Shafts : ScriptableRenderPass
    {
        static readonly int ShaftsId = Shader.PropertyToID("_Shafts");
        static readonly Vector4 Whole = new Vector4(1f, 1f, 0f, 0f);

        sealed class Sheet
        {
            public Material Look;
            public TextureHandle From;
            public int Pass;
        }

        readonly Material look;

        /// <summary>How strong they are now: 0 where neither sun nor moon gets.</summary>
        public float Strength;

        public Shafts()
        {
            look = new Material(Art.Load<Shader>("Shaders/Shafts"));
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            RenderPipelineManager.beginCameraRendering += Join;
        }

        public void Drop()
        {
            RenderPipelineManager.beginCameraRendering -= Join;
            Object.Destroy(look);
        }

        void Join(ScriptableRenderContext context, Camera eye)
        {
            if (Strength < 0.01f || Settings.Now.Beauty == Beauty.Low || !eye.CompareTag("MainCamera")) return;
            bool high = Settings.Now.Beauty == Beauty.High;
            look.SetVector(ShaftsId, new Vector4(Strength, high ? 20f : 12f, high ? 84f : 50f, 0f));
            eye.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var given = frame.Get<UniversalResourceData>();
            RenderTextureDescriptor size = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
            size.width = Mathf.Max(1, size.width / 2);
            size.height = Mathf.Max(1, size.height / 2);
            size.msaaSamples = 1;
            size.depthStencilFormat = GraphicsFormat.None;
            size.graphicsFormat = GraphicsFormat.B10G11R11_UFloatPack32;
            TextureHandle small = UniversalRenderer.CreateRenderGraphTexture(graph, size, "Shafts", false);
            Add(graph, "Gather shafts", given.cameraDepthTexture, small, 0);
            Add(graph, "Lay shafts over", small, given.activeColorTexture, 1);
        }

        void Add(RenderGraph graph, string title, TextureHandle from, TextureHandle to, int number)
        {
            using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass(title, out Sheet sheet);
            (sheet.Look, sheet.From, sheet.Pass) = (look, from, number);
            builder.UseTexture(from);
            builder.UseAllGlobalTextures(true);
            builder.SetRenderAttachment(to, 0);
            builder.SetRenderFunc<Sheet>((s, context) => Blitter.BlitTexture(context.cmd, s.From, Whole, s.Look, s.Pass));
        }
    }
}
