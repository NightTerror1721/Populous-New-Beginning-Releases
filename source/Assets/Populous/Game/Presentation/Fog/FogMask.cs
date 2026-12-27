using System;
using Populous.Core.Identity;
using Populous.Simulation.Visibility;

namespace Populous.Presentation.Fog
{
    /// <summary>
    /// The fog of war one viewer is drawn (plan F13.12 PR B): two bytes a cell, row-major with row = z, the layout of the
    /// fog texture (RG8). R = explored (the black fog), G = shown (the grey fog, PR C), 255 = yes. <see cref="Sync"/> takes the
    /// layer's state when its <see cref="IVisibilityView.Version"/> or the viewer changes; <see cref="Step"/> moves the drawn
    /// bytes towards it so the clouds open and close softly. No engine types: the texture wrapper uploads <see cref="Drawn"/>.
    /// </summary>
    public sealed class FogMask : IFogLift
    {
        private byte[] _target = Array.Empty<byte>();
        private byte[] _drawn = Array.Empty<byte>();
        private IVisibilityView _view;
        private TribeId _viewer;
        private int _version = int.MinValue;
        private bool _moving;
        private float _carry; // the part of a byte step left over from the last Step, so the fade's length does not depend on the frame rate
        private bool _dirtyAll = true;
        private bool[] _dirtyBlocks = Array.Empty<bool>();
        private int _dirtyCount;

        /// <summary>Side of the square blocks of cells <see cref="TakeDirty"/> reports.</summary>
        public const int DirtyBlock = 16;

        /// <summary>Cells a side (0 before the first <see cref="Sync"/>).</summary>
        public int Side { get; private set; }

        /// <summary>True when the black fog is drawn for the viewer (the exploration rule is on and the viewer is a tribe without the cheat).</summary>
        public bool BlackOn { get; private set; }

        /// <summary>True when the grey fog applies to the viewer (the line-of-sight rule is on and the viewer is a tribe without the cheat).</summary>
        public bool GreyOn { get; private set; }

        /// <summary>Either fog applies: the texture is bound.</summary>
        public bool Active => BlackOn || GreyOn;

        /// <summary>The bytes drawn now: R, G per cell.</summary>
        public ReadOnlySpan<byte> Drawn => _drawn;

        /// <summary>The drawn bytes' array (the texture's upload).</summary>
        internal byte[] DrawnBuffer => _drawn;

        /// <summary>The bytes the drawn ones move towards.</summary>
        public ReadOnlySpan<byte> Target => _target;

        /// <summary>
        /// Takes <paramref name="view"/>'s state for <paramref name="viewer"/> when it changed; a new layer or viewer is taken at
        /// once, without a fade. True when the drawn bytes changed.
        /// </summary>
        public bool Sync(IVisibilityView view, TribeId viewer)
        {
            bool applies = view != null && view.Enabled && !viewer.IsNeutral && !view.IgnoresFog(viewer);
            bool snap = !ReferenceEquals(view, _view) || viewer != _viewer || applies != Active;
            _view = view;
            _viewer = viewer;
            BlackOn = applies && view.ExplorationOn;
            GreyOn = applies && view.LineOfSightOn;
            if (!applies)
            {
                _moving = false;
                _version = int.MinValue;
                return snap;
            }

            int side = view.Metrics.CellsPerSide;
            if (side != Side)
            {
                Side = side;
                _target = new byte[side * side * 2];
                _drawn = new byte[_target.Length];
                snap = true;
            }

            if (!snap && view.Version == _version)
            {
                return false;
            }

            _version = view.Version;
            byte partners = view.PartnersOf(viewer);
            bool lineOfSight = view.LineOfSightOn;
            bool exploration = view.ExplorationOn;
            int cells = side * side;
            bool changed = false;
            for (int i = 0; i < cells; i++)
            {
                bool explored = !exploration || (view.ExploredMask(i) & partners) != 0;
                bool shown = lineOfSight ? (view.SeenMask(i) & partners) != 0 : explored;
                byte r = explored ? byte.MaxValue : (byte)0;
                byte g = shown ? byte.MaxValue : (byte)0;
                int k = i << 1;
                changed |= _target[k] != r || _target[k + 1] != g;
                _target[k] = r;
                _target[k + 1] = g;
            }

            if (snap)
            {
                Buffer.BlockCopy(_target, 0, _drawn, 0, _target.Length);
                _moving = false;
                _dirtyAll = true;
                return true;
            }

            _moving |= changed;
            return false;
        }

        /// <summary>
        /// How far grid point (<paramref name="x"/>, <paramref name="z"/>) (wrapped) keeps its own height, 0 … 1: the CPU twin of
        /// the shader's <c>FogPointExplored</c> (the mean of its four cells' drawn R, times 4, at most 1). 1 without black fog.
        /// </summary>
        public float PointExplored(int x, int z)
        {
            if (!BlackOn || Side == 0)
            {
                return 1f;
            }

            int mask = Side - 1;
            int x0 = (x - 1) & mask, x1 = x & mask, z0 = (z - 1) & mask, z1 = z & mask;
            int sum = _drawn[((z0 * Side) + x0) << 1] + _drawn[((z0 * Side) + x1) << 1]
                + _drawn[((z1 * Side) + x0) << 1] + _drawn[((z1 * Side) + x1) << 1];
            return Math.Min(1f, sum / 255f);
        }

        /// <summary>
        /// How much of its height grid point (<paramref name="x"/>, <paramref name="z"/>) keeps, 0 … 1: what the
        /// ground texture's G holds (FogOfWarView; the terrain's deck reads it): the most of <see cref="PointExplored"/> here and, times 1 - r / 4, at the points r = 1 … 3 cells away
        /// in the eight directions; then eased with 3t² - 2t³). 1 without black fog.
        /// </summary>
        public float PointLift(int x, int z)
        {
            float lift = PointExplored(x, z);
            if (lift >= 1f)
            {
                return 1f;
            }

            for (int r = 1; r <= 3; r++)
            {
                float w = 1f - (r * 0.25f);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx != 0 || dz != 0)
                        {
                            lift = Math.Max(lift, PointExplored(x + (dx * r), z + (dz * r)) * w);
                        }
                    }
                }
            }

            return lift * lift * (3f - (2f * lift));
        }

        /// <summary>
        /// Takes the blocks of <see cref="DirtyBlock"/>² cells whose explored value (R) changed since the last call: each block's
        /// index (row by row, <c>Side / DirtyBlock</c> a row) is set in <paramref name="blocks"/> (sized to it, cleared here);
        /// <paramref name="all"/> = the whole map (a snap, a new map, the first call). False = nothing changed. 0 B once sized.
        /// </summary>
        public bool TakeDirty(ref bool[] blocks, out bool all)
        {
            int per = Math.Max(1, Side / DirtyBlock);
            if (_dirtyBlocks.Length != per * per)
            {
                _dirtyBlocks = new bool[per * per];
                _dirtyAll = true;
            }

            if (blocks == null || blocks.Length != _dirtyBlocks.Length)
            {
                blocks = new bool[_dirtyBlocks.Length];
            }

            all = _dirtyAll;
            bool any = all || _dirtyCount > 0;
            Array.Copy(_dirtyBlocks, blocks, blocks.Length);
            Array.Clear(_dirtyBlocks, 0, _dirtyBlocks.Length);
            _dirtyAll = false;
            _dirtyCount = 0;
            return any;
        }

        private void MarkDirty(int cell)
        {
            int per = Side / DirtyBlock;
            if (per == 0 || _dirtyBlocks.Length != per * per)
            {
                _dirtyAll = true;
                return;
            }

            int block = ((cell / Side / DirtyBlock) * per) + (cell % Side / DirtyBlock);
            if (!_dirtyBlocks[block])
            {
                _dirtyBlocks[block] = true;
                _dirtyCount++;
            }
        }

        /// <summary>
        /// <see cref="PointLift"/> of every grid point into <paramref name="lift"/> (Side², row by row), with
        /// <paramref name="explored"/> (same size) kept as each point's <see cref="PointExplored"/>. 0 B.
        /// </summary>
        public void FillLift(float[] explored, float[] lift) => FillLift(explored, lift, true, 0, 0, Side - 1, Side - 1);

        /// <summary>
        /// As <see cref="FillLift(float[], float[])"/>, only where cells (<paramref name="minX"/>, <paramref name="minZ"/>) …
        /// (<paramref name="maxX"/>, <paramref name="maxZ"/>) changed (a block from <see cref="TakeDirty"/>): their corner points'
        /// <paramref name="explored"/> and the lift of the points within three cells of those. <paramref name="explored"/> and
        /// <paramref name="lift"/> must hold the previous state elsewhere. 0 B.
        /// </summary>
        public void FillLift(float[] explored, float[] lift, bool all, int minX, int minZ, int maxX, int maxZ)
        {
            int side = Side;
            int mask = side - 1;
            // Points touched by the cells: x .. x + 1; their lift reaches three points further.
            int ex0 = minX, ex1 = maxX + 1, ez0 = minZ, ez1 = maxZ + 1;
            int lx0 = ex0 - 3, lx1 = ex1 + 3, lz0 = ez0 - 3, lz1 = ez1 + 3;
            if (all || lx1 - lx0 + 1 >= side || lz1 - lz0 + 1 >= side)
            {
                ex0 = ez0 = lx0 = lz0 = 0;
                ex1 = ez1 = lx1 = lz1 = side - 1;
            }

            for (int z = ez0; z <= ez1; z++)
            {
                int row = (z & mask) * side;
                for (int x = ex0; x <= ex1; x++)
                {
                    explored[row + (x & mask)] = PointExplored(x, z);
                }
            }

            for (int z = lz0; z <= lz1; z++)
            {
                int zw = z & mask;
                for (int x = lx0; x <= lx1; x++)
                {
                    int xw = x & mask;
                    float best = explored[(zw * side) + xw];
                    if (best < 1f)
                    {
                        for (int r = 1; r <= 3; r++)
                        {
                            float w = 1f - (r * 0.25f);
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                int row = ((zw + (dz * r)) & mask) * side;
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    if (dx != 0 || dz != 0)
                                    {
                                        best = Math.Max(best, explored[row + ((xw + (dx * r)) & mask)] * w);
                                    }
                                }
                            }
                        }

                        best = best * best * (3f - (2f * best));
                    }

                    lift[(zw * side) + xw] = best;
                }
            }
        }

        /// <summary>
        /// Moves the drawn bytes towards the target by <paramref name="seconds"/> / <paramref name="fadeSeconds"/> of the way from
        /// 0 to 255 (at once when <paramref name="fadeSeconds"/> ≤ 0). True when they changed. 0 B.
        /// </summary>
        public bool Step(float seconds, float fadeSeconds)
        {
            if (!_moving)
            {
                return false;
            }

            int step;
            if (fadeSeconds <= 0f)
            {
                step = 255;
            }
            else
            {
                float exact = (255f * Math.Max(0f, seconds) / fadeSeconds) + _carry;
                step = (int)exact;
                _carry = exact - step;
                if (step == 0)
                {
                    return false;
                }
            }

            bool still = false;
            for (int k = 0; k < _target.Length; k++)
            {
                int d = _drawn[k], t = _target[k];
                if (d == t)
                {
                    continue;
                }

                d = d < t ? Math.Min(t, d + step) : Math.Max(t, d - step);
                _drawn[k] = (byte)d;
                if ((k & 1) == 0)
                {
                    MarkDirty(k >> 1);
                }
                still |= d != t;
            }

            _moving = still;
            if (!still)
            {
                _carry = 0f;
            }

            return true;
        }
    }
}
