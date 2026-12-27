using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>The frames of one effect strip side by side in one texture, so a single graphic draws any of them.</summary>
    public sealed class StripSheet : IDisposable
    {
        private readonly RenderTexture _texture;

        private StripSheet(RenderTexture texture, int frames, Vector2Int size)
        {
            _texture = texture;
            Frames = frames;
            FrameSize = size;
        }

        /// <summary>The sheet.</summary>
        public Texture Texture => _texture;

        /// <summary>Frames.</summary>
        public int Frames { get; }

        /// <summary>One frame's size in texels (= virtual px: the effect sprites are drawn at the original's size).</summary>
        public Vector2Int FrameSize { get; }

        /// <summary>The uv rect (x0, y0, x1, y1) of frame <paramref name="frame"/>.</summary>
        public Vector4 Uv(int frame)
        {
            int f = ((frame % Frames) + Frames) % Frames;
            return new Vector4(f / (float)Frames, 0f, (f + 1) / (float)Frames, 1f);
        }

        /// <summary>A sheet of <paramref name="frames"/> (all of the first frame's size), or null when there are none.</summary>
        public static StripSheet Build(IReadOnlyList<Texture2D> frames)
        {
            if (frames == null || frames.Count == 0 || frames[0] == null)
            {
                return null;
            }

            int w = frames[0].width, h = frames[0].height;
            var texture = new RenderTexture(w * frames.Count, h, 0, RenderTextureFormat.ARGB32)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Announce sheet",
            };
            texture.Create();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;
            GL.Clear(true, true, Color.clear);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, texture.width, texture.height, 0);
            for (int i = 0; i < frames.Count; i++)
            {
                if (frames[i] != null)
                {
                    Graphics.DrawTexture(new Rect(i * w, 0, w, h), frames[i]);
                }
            }

            GL.PopMatrix();
            RenderTexture.active = previous;
            return new StripSheet(texture, frames.Count, new Vector2Int(w, h));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_texture != null)
            {
                _texture.Release();
                UnityEngine.Object.Destroy(_texture);
            }
        }
    }
}
