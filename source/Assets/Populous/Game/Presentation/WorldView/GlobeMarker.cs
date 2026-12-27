using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>One marker for the GPU: map position in cells and the packed shape, colour, flags and icon (12 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct GlobeMarker
    {
        /// <summary>Bytes per marker in the buffer.</summary>
        public const int Stride = 12;

        /// <summary>Colour indices of the tribes (0 … 7, the tribe index).</summary>
        public const int TribeColours = 8;

        /// <summary>Colour index of wild people.</summary>
        public const byte WildColour = 8;

        /// <summary>Colour index of trees.</summary>
        public const byte TreeColour = 9;

        /// <summary>Colour index of things of no tribe (the vault, the prison).</summary>
        public const byte NeutralColour = 10;

        /// <summary>Colours in the shaders' tables (8 tribes, wild, tree, neutral).</summary>
        public const int Colours = 11;

        public static readonly Color32 Wild = new Color32(0x75, 0x75, 0x75, 255);

        public static readonly Color32 Tree = new Color32(0x2f, 0xab, 0x63, 255);

        /// <summary>Things of no tribe (the vault, the prison, a fight).</summary>
        public static readonly Color32 Neutral = new Color32(158, 153, 143, 255);

        /// <summary>Map x, cells.</summary>
        public float X;

        /// <summary>Map z, cells.</summary>
        public float Z;

        /// <summary>Shape | colour &lt;&lt; 8 | fit &lt;&lt; 12 | flags &lt;&lt; 16 | icon &lt;&lt; 24.</summary>
        public uint Packed;

        /// <summary>A marker.</summary>
        /// <param name="fit">An icon's box, cells (1 … 15; 0 its own size): the icon fills that square, keeping its shape.</param>
        public GlobeMarker(float x, float z, GlobeShape shape, int colour, GlobeMarkerFlags flags, int icon = 0, int fit = 0)
        {
            X = x;
            Z = z;
            // The fit is clamped first, in a local: a ?: inside the packing loses the colour already computed under IL2CPP
            // (every marker in colour 0 in builds; plan F18.1 P2, checked by the architecture tests).
            uint box = (uint)Math.Clamp(fit, 0, 15);
            Packed = (uint)shape | ((uint)(colour & 0xf) << 8) | (box << 12) | ((uint)flags << 16) | ((uint)(icon & 0xff) << 24);
        }

        /// <summary>The shape.</summary>
        public GlobeShape Shape => (GlobeShape)(Packed & 0xff);

        /// <summary>The colour index (tribe 0 … 7, <see cref="WildColour"/>, <see cref="TreeColour"/>).</summary>
        public int Colour => (int)((Packed >> 8) & 0xf);

        /// <summary>The icon's box, cells (0: its own size).</summary>
        public int Fit => (int)((Packed >> 12) & 0xf);

        /// <summary>The flags.</summary>
        public GlobeMarkerFlags Flags => (GlobeMarkerFlags)((Packed >> 16) & 0xff);

        /// <summary>The icon (<see cref="GlobeIcons"/> index) of an <see cref="GlobeShape.Icon"/>.</summary>
        public int Icon => (int)(Packed >> 24);

        /// <summary>The map position, cells.</summary>
        public Vector2 Position => new Vector2(X, Z);
    }
}
