using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The effect sprites packed on the GPU into the pages of one texture array, so the batch draws them all with one texture
    /// in one draw call, in their true distance order whatever page each is on. A frame is copied in the first time it is drawn
    /// (<see cref="Graphics.CopyTexture(Texture, int, int, int, int, int, int, Texture, int, int, int, int)"/>, or through a
    /// temporary render texture when its format differs), on shelves with one clear texel around it so point sampling never
    /// reaches a neighbour. A new page is cleared on the GPU; when the array is full it grows to twice its pages (the old ones
    /// copied over on the GPU). The frames need not be readable, and a mod's textures join the same way.
    /// </summary>
    internal sealed class EffectAtlas : IDisposable
    {
        /// <summary>Side of a page, texels.</summary>
        public const int PageSide = 2048;

        private const int Pad = 1;
        private const GraphicsFormat PageFormat = GraphicsFormat.R8G8B8A8_SRGB;
        private const CopyTextureSupport Needed = CopyTextureSupport.Basic | CopyTextureSupport.DifferentTypes | CopyTextureSupport.TextureToRT;

        private readonly Dictionary<Texture, Slot> _slots = new Dictionary<Texture, Slot>();
        private RenderTexture _pages;
        private int _pageCount;
        private int _shelfX;
        private int _shelfY;
        private int _shelfHeight;

        /// <summary>True when the device can copy into a texture array (false in a headless run: nothing is drawn then).</summary>
        public static bool Supported => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
            && (SystemInfo.copyTextureSupport & Needed) == Needed && SystemInfo.supports2DArrayTextures;

        /// <summary>Pages used so far.</summary>
        public int PageCount => _pageCount;

        /// <summary>The pages (a 2D texture array), or null before the first frame is copied in.</summary>
        public Texture Pages => _pages;

        /// <summary>
        /// The uv rectangle (x, y, width, height) and page of <paramref name="texture"/>, copied in the first time; false when it
        /// cannot be (no texture, too large, or no device).
        /// </summary>
        public bool TryGet(Texture2D texture, out Vector4 uv, out int page)
        {
            if (texture != null && _slots.TryGetValue(texture, out Slot slot))
            {
                uv = slot.Uv;
                page = slot.Page;
                return true;
            }

            uv = default;
            page = -1;
            return texture != null && Add(texture, out uv, out page);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_pages != null)
            {
                _pages.Release();
                EffectQuadPool.Release(_pages);
                _pages = null;
            }

            _pageCount = 0;
            _slots.Clear();
        }

        private bool Add(Texture2D texture, out Vector4 uv, out int page)
        {
            uv = default;
            page = -1;
            int width = texture.width;
            int height = texture.height;
            if (!Supported || width + (2 * Pad) > PageSide || height + (2 * Pad) > PageSide)
            {
                return false;
            }

            if (_pageCount == 0)
            {
                NewPage();
            }

            if (_shelfX + width + (2 * Pad) > PageSide)
            {
                NextShelf();
            }

            if (_shelfY + height + (2 * Pad) > PageSide)
            {
                NewPage();
            }

            int x = _shelfX + Pad;
            int y = _shelfY + Pad;
            page = _pageCount - 1;
            Copy(texture, _pages, page, x, y);
            _shelfX += width + (2 * Pad);
            _shelfHeight = Math.Max(_shelfHeight, height + (2 * Pad));
            uv = new Vector4(x / (float)PageSide, y / (float)PageSide, width / (float)PageSide, height / (float)PageSide);
            _slots[texture] = new Slot { Page = page, Uv = uv };
            return true;
        }

        private void NextShelf()
        {
            _shelfY += _shelfHeight;
            _shelfX = 0;
            _shelfHeight = 0;
        }

        private void NewPage()
        {
            if (_pages == null || _pageCount == _pages.volumeDepth)
            {
                Grow(_pages == null ? 1 : _pages.volumeDepth * 2);
            }

            // Cleared (fully transparent) on the GPU: no CPU copy of a page is ever made.
            RenderTexture active = RenderTexture.active;
            Graphics.SetRenderTarget(_pages, 0, CubemapFace.Unknown, _pageCount);
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = active;
            _pageCount++;
            _shelfX = 0;
            _shelfY = 0;
            _shelfHeight = 0;
        }

        private void Grow(int pages)
        {
            var descriptor = new RenderTextureDescriptor(PageSide, PageSide, PageFormat, GraphicsFormat.None)
            {
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = pages,
                useMipMap = false,
                autoGenerateMips = false,
                msaaSamples = 1,
            };
            var grown = new RenderTexture(descriptor)
            {
                name = "Effects atlas",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            grown.Create();
            if (_pages != null)
            {
                for (int p = 0; p < _pageCount; p++)
                {
                    Graphics.CopyTexture(_pages, p, 0, grown, p, 0);
                }

                _pages.Release();
                EffectQuadPool.Release(_pages);
            }

            _pages = grown;
        }

        private static void Copy(Texture2D source, RenderTexture target, int page, int x, int y)
        {
            int width = source.width;
            int height = source.height;
            if (source.graphicsFormat == PageFormat)
            {
                Graphics.CopyTexture(source, 0, 0, 0, 0, width, height, target, page, 0, x, y);
                return;
            }

            // Another format (a linear or RGB texture, a mod's): drawn 1:1 into a page-format target, then copied.
            RenderTexture active = RenderTexture.active;
            RenderTexture temporary = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, PageFormat, GraphicsFormat.None));
            Graphics.Blit(source, temporary); // same size: every pixel samples one texel's centre
            RenderTexture.active = active;
            Graphics.CopyTexture(temporary, 0, 0, 0, 0, width, height, target, page, 0, x, y);
            RenderTexture.ReleaseTemporary(temporary);
        }

        private struct Slot
        {
            public int Page;
            public Vector4 Uv;
        }
    }
}
