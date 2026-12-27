using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Populous.Presentation.Fog
{
    /// <summary>
    /// The black fog's volume (truly volumetric, almost black): one full-screen URP pass after the opaque world. Per pixel it
    /// rebuilds the drawn point from the scene depth (the sky: up to the longest march) and marches the ray through a body of
    /// animated 3D noise (<see cref="FogNoiseVolume"/>) that fills the unexplored land from its floor to the fog's top; the
    /// result is blended over the scene (premultiplied light, alpha = what passes). Enqueued for one camera from
    /// <see cref="RenderPipelineManager.beginCameraRendering"/>, only while the black fog is on; no renderer asset change.
    /// </summary>
    public sealed class FogVolumePass : ScriptableRenderPass, IDisposable
    {
        private static readonly int NoiseId = Shader.PropertyToID("_FogNoise3D");

        private readonly Material _material;
        private Texture3D _noise;
        private Camera _camera;

        private sealed class PassData
        {
            public Material Material;
            public int Pass;
        }

        private sealed class CompositeData
        {
            public Material Material;
            public TextureHandle Fog;
        }

        /// <summary>A pass with the fog's shader (Resources "Fog/FogVolume"); disabled when it is missing.</summary>
        public FogVolumePass()
        {
            Shader shader = Resources.Load<Shader>("Fog/FogVolume");
            if (shader != null && shader.isSupported)
            {
                _material = new Material(shader) { name = "Fog volume", hideFlags = HideFlags.HideAndDontSave };
            }

            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            FogNoiseVolume.VoxelsIfReady(); // start the noise's build now, off the main thread
            ConfigureInput(ScriptableRenderPassInput.Depth);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        /// <summary>The camera the fog is drawn for (the match's); null = none.</summary>
        public Camera Camera
        {
            get => _camera;
            set => _camera = value;
        }

        /// <summary>March at half the screen's resolution into a target of its own, then blend it up over the scene.</summary>
        public bool HalfResolution { get; set; }

        /// <summary>Drawn this frame (the black fog applies).</summary>
        public bool Active { get; set; }

        /// <inheritdoc />
        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (_material == null)
            {
                return;
            }

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (!HalfResolution)
            {
                AddMarch(renderGraph, resources, resources.activeColorTexture, MarchBlendedPass);
                return;
            }

            // Pass 0 marches into a half-size (light, transmittance) target; pass 1 blends it up (bilinear) over the scene.
            UniversalCameraData camera = frameData.Get<UniversalCameraData>();
            RenderTextureDescriptor descriptor = camera.cameraTargetDescriptor;
            descriptor.width = Math.Max(1, descriptor.width / 2);
            descriptor.height = Math.Max(1, descriptor.height / 2);
            descriptor.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
            descriptor.depthStencilFormat = GraphicsFormat.None;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = 1;
            TextureHandle half = UniversalRenderer.CreateRenderGraphTexture(renderGraph, descriptor, "Populous fog (half)", false,
                FilterMode.Bilinear, TextureWrapMode.Clamp);
            AddMarch(renderGraph, resources, half, MarchPass);

            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Populous fog composite", out CompositeData data))
            {
                data.Material = _material;
                data.Fog = half;
                builder.UseTexture(half, AccessFlags.Read);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.AllowGlobalStateModification(false);
                builder.SetRenderFunc((CompositeData d, RasterGraphContext context) =>
                    Blitter.BlitTexture(context.cmd, d.Fog, new Vector4(1f, 1f, 0f, 0f), d.Material, CompositePass));
            }
        }

        // Shader passes: 0 = march into its own target (no blend), 1 = blend the half target up, 2 = march blended over the scene.
        private const int MarchPass = 0;
        private const int CompositePass = 1;
        private const int MarchBlendedPass = 2;

        private void AddMarch(RenderGraph renderGraph, UniversalResourceData resources, TextureHandle target, int pass)
        {
            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass("Populous fog volume", out PassData data))
            {
                data.Material = _material;
                data.Pass = pass;
                builder.SetRenderAttachment(target, 0, pass == MarchBlendedPass ? AccessFlags.ReadWrite : AccessFlags.Write);
                if (resources.cameraDepthTexture.IsValid())
                {
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                }

                builder.AllowGlobalStateModification(false);
                builder.SetRenderFunc((PassData d, RasterGraphContext context) =>
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.Pass, MeshTopology.Triangles, 3));
            }
        }

        /// <summary>Stops drawing and frees the material and the noise.</summary>
        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Destroy(_material);
            Destroy(_noise);
            _noise = null;
        }

        /// <summary>
        /// Makes the noise cube a global for every shader that draws the fog (the pass and the globe) once its worker is done;
        /// false until then.
        /// </summary>
        public bool PrepareNoise()
        {
            if (_noise == null)
            {
                byte[] voxels = FogNoiseVolume.VoxelsIfReady();
                if (voxels == null)
                {
                    return false;
                }

                int side = FogNoiseVolume.Side;
                _noise = new Texture3D(side, side, side, TextureFormat.R8, false)
                {
                    name = "Fog noise",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                _noise.SetPixelData(voxels, 0);
                _noise.Apply(false, true);
            }

            Shader.SetGlobalTexture(NoiseId, _noise);
            return true;
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!Active || _material == null || camera == null || camera != _camera)
            {
                return;
            }

            if (!PrepareNoise())
            {
                return; // still building on a worker thread; the ground under the fog is already dark
            }

            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        private static void Destroy(UnityEngine.Object o)
        {
            if (o == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(o);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(o);
            }
        }
    }
}
