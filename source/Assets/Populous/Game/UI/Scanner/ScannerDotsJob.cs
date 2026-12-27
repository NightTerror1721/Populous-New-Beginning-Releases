using Unity.Burst;
using Unity.Collections;
using UnityEngine;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// The scanner's frame: the ground copied, then every dot stamped in order, centred on its pixel and wrapping at the edges.
    /// A stamp is a <see cref="MaxStamp"/>² mask per kind: 0 nothing, 1 fill, 2 ring.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    public struct ScannerDotsJob : Unity.Jobs.IJob
    {
        /// <summary>Largest stamp side.</summary>
        public const int MaxStamp = 31;

        /// <summary>The frame (the texture's own pixels).</summary>
        public NativeArray<Color32> Pixels;

        /// <summary>The dots; the first <see cref="Count"/> are drawn.</summary>
        [ReadOnly] public NativeArray<ScannerDot> Dots;

        /// <summary>The ground.</summary>
        [ReadOnly] public NativeArray<Color32> Base;

        /// <summary>Fill colour by [kind × 9 + tribe].</summary>
        [ReadOnly] public NativeArray<Color32> Fills;

        /// <summary>Ring colour by [kind × 9 + tribe].</summary>
        [ReadOnly] public NativeArray<Color32> Outlines;

        /// <summary>Stamp masks, <see cref="MaxStamp"/>² bytes per kind.</summary>
        [ReadOnly] public NativeArray<byte> Masks;

        /// <summary>Stamp side per kind.</summary>
        [ReadOnly] public NativeArray<int> Sizes;

        /// <summary>Dots to draw.</summary>
        public int Count;

        /// <summary>Texture side (power of two).</summary>
        public int Side;

        /// <inheritdoc/>
        public void Execute()
        {
            NativeArray<Color32>.Copy(Base, Pixels);
            int mask = Side - 1;
            for (int d = 0; d < Count; d++)
            {
                ScannerDot dot = Dots[d];
                int kind = dot.Kind;
                int size = Sizes[kind];
                int colour = (kind * ScannerColours.TribeColumns) + dot.Tribe;
                Color32 fill = Fills[colour];
                Color32 ring = Outlines[colour];
                int stamp = kind * MaxStamp * MaxStamp;
                int x0 = dot.X - (size >> 1), y0 = dot.Y - (size >> 1);
                for (int j = 0; j < size; j++)
                {
                    int row = ((y0 + j) & mask) * Side;
                    int maskRow = stamp + (j * MaxStamp);
                    for (int i = 0; i < size; i++)
                    {
                        byte m = Masks[maskRow + i];
                        if (m != 0)
                        {
                            Pixels[row + ((x0 + i) & mask)] = m == 1 ? fill : ring;
                        }
                    }
                }
            }
        }
    }
}
