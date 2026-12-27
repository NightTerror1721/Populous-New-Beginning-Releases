using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using Unity.Collections;
using UnityEngine;

namespace Populous.UI.Scanner
{
    /// <summary>The world's colour tables for the scanner's ground (the composition root reads them from the world asset).</summary>
    public interface IScannerLook
    {
        /// <summary>The height-colour table, 1,152 rows × 256 lights → colour code (= palette index); empty: no world.</summary>
        ReadOnlySpan<byte> HeightColours { get; }

        /// <summary>The world's 256 colours; empty: no world.</summary>
        ReadOnlySpan<Color32> Palette { get; }

        /// <summary>The ground light of grid point (<paramref name="x"/>, <paramref name="z"/>), 0 … 255.</summary>
        int LightAt(int x, int z);
    }
}
