using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// How a strip's pixels were decoded. All three are drawn with ordinary alpha blending, as the 1.5 does: the strength is
    /// baked into the frames' alpha.
    /// </summary>
    public enum EffectBlend : byte
    {
        /// <summary>Palette colours, opaque, cut out.</summary>
        Opaque = 0,

        /// <summary>Palette colours at a third of full strength (smoke, lightning).</summary>
        Ghost = 1,

        /// <summary>Tint block and strength per pixel (fire, explosions, sparkles, smoke clouds).</summary>
        Tinted = 2,
    }
}
