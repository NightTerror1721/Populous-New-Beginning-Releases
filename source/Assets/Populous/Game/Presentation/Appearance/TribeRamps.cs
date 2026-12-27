using System;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Data.Looks;
using UnityEngine;

namespace Populous.Presentation.Appearance
{
    /// <summary>
    /// The tribes' colour ramps of a match as the global texture the recolouring shaders read (plan F19.4.4,
    /// <c>TribeRecolour.hlsl</c>): 8 shades × 8 tribes, row = tribe − 1, sRGB, point filtered. Until <see cref="Apply"/>
    /// the shaders keep the art's own colours.
    /// </summary>
    public sealed class TribeRamps : IDisposable
    {
        private static readonly int RampsId = Shader.PropertyToID("_TribeRamps");
        private static readonly int ReadyId = Shader.PropertyToID("_TribeRampsReady");

        private Texture2D _texture;

        /// <summary>The ramps applied last (null before the first).</summary>
        public MatchTribeLooks Looks { get; private set; }

        /// <summary>The RGB (0xRRGGBB) of shade <paramref name="shade"/> of <paramref name="tribe"/>'s colour, as drawn.</summary>
        public static uint ShadeOf(MatchTribeLooks looks, TribeColours colours, TribeId tribe, int shade) =>
            colours.TryGet(looks.Get(tribe).ColourId, out TribeColourDefinition colour) ? colour.Shade(shade) : 0x808080u;

        /// <summary>Fills the ramps from each tribe's colour and makes them the shaders' global.</summary>
        /// <exception cref="ArgumentNullException">No looks or no colours.</exception>
        public void Apply(MatchTribeLooks looks, TribeColours colours)
        {
            if (looks == null)
            {
                throw new ArgumentNullException(nameof(looks));
            }

            if (colours == null)
            {
                throw new ArgumentNullException(nameof(colours));
            }

            if (_texture == null)
            {
                _texture = new Texture2D(TribeColourDefinition.Shades, TribeId.MaxTribes, TextureFormat.RGBA32, false, false)
                {
                    name = "Tribe ramps",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave,
                };
            }

            var pixels = new Color32[TribeColourDefinition.Shades * TribeId.MaxTribes];
            for (int t = 0; t < TribeId.MaxTribes; t++)
            {
                TribeId tribe = TribeId.FromRaw((byte)(t + 1));
                for (int k = 0; k < TribeColourDefinition.Shades; k++)
                {
                    uint rgb = ShadeOf(looks, colours, tribe, k);
                    pixels[(t * TribeColourDefinition.Shades) + k] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                }
            }

            _texture.SetPixels32(pixels);
            _texture.Apply(false, false);
            Shader.SetGlobalTexture(RampsId, _texture);
            Shader.SetGlobalFloat(ReadyId, 1f);
            Looks = looks;
        }

        /// <summary>Back to the art's own colours.</summary>
        public static void Clear() => Shader.SetGlobalFloat(ReadyId, 0f);

        /// <inheritdoc />
        public void Dispose()
        {
            Clear();
            if (_texture != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_texture);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_texture);
                }

                _texture = null;
            }
        }
    }
}
