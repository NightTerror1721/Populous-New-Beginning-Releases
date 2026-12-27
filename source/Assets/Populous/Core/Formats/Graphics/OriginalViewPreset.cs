using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// One 94-byte view preset of <c>VCONFIG0.DAT</c> / <c>VCONFIG1.DAT</c>. Only the fields the game is known to use are read.
    /// </summary>
    public readonly struct OriginalViewPreset
    {
        /// <summary>Bytes per preset.</summary>
        public const int Size = 94;

        /// <summary>Gamut points per preset (near left, near right, far right, far left).</summary>
        public const int GamutPointCount = 4;

        /// <summary>A preset from its fields.</summary>
        public OriginalViewPreset(int curvatureK, int viewCells, int scaleX, int scaleY, int eyeDistance, int tiltSteps,
            short pivotOffsetPixels, short skyHorizonRow, short screenWidth, short screenHeight, short[] gamut)
        {
            CurvatureK = curvatureK;
            ViewCells = viewCells;
            ScaleX = scaleX;
            ScaleY = scaleY;
            EyeDistance = eyeDistance;
            TiltSteps = tiltSteps;
            PivotOffsetPixels = pivotOffsetPixels;
            SkyHorizonRow = skyHorizonRow;
            ScreenWidth = screenWidth;
            ScreenHeight = screenHeight;
            Gamut = gamut ?? new short[GamutPointCount * 2];
        }

        /// <summary>Curvature constant K at offset 0 (0 = flat).</summary>
        public int CurvatureK { get; }

        /// <summary>Cells drawn across at offset 4; 0 = from the gamut points.</summary>
        public int ViewCells { get; }

        /// <summary>Projection scale x at offset 8.</summary>
        public int ScaleX { get; }

        /// <summary>Projection scale y at offset 12 (focal length = scale / 32 pixels).</summary>
        public int ScaleY { get; }

        /// <summary>Eye distance in render units (256 per cell) at offset 16.</summary>
        public int EyeDistance { get; }

        /// <summary>Tilt in 2,048 steps at offset 32.</summary>
        public int TiltSteps { get; }

        /// <summary>Pivot below the screen centre, in pixels, at 0x2C (inferred beyond mode 0).</summary>
        public short PivotOffsetPixels { get; }

        /// <summary>Clear lines at 0x2E: the screen rows the sky rectangle covers.</summary>
        public short SkyHorizonRow { get; }

        /// <summary>Screen width the mode was tuned for, at 0x30 (first preset of a mode).</summary>
        public short ScreenWidth { get; }

        /// <summary>Screen height the mode was tuned for, at 0x32.</summary>
        public short ScreenHeight { get; }

        /// <summary>The four gamut points as x, z pairs in cells from the focus, at 0x44 – 0x53.</summary>
        public short[] Gamut { get; }
    }
}
