using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Resources;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// The fog of war of every tribe. Per cell and tribe: how many of the tribe's sight sources see it now (a <c>ushort</c>
    /// count), whether the tribe has ever seen it (explored) and whether it is seen for good (a <c>reveal-fog</c> area, the
    /// 1.5's FoggedTurn −1). Masks hold one bit per playable tribe (raw − 1). Tribes whose alliance is mutual share their sight
    /// (the 1.5's sight partners).
    /// <para>The two level rules decide what a viewer is shown (<see cref="IsShown(TribeId, int)"/>): with
    /// <see cref="LevelRules.LineOfSight"/> only what is seen now; with <see cref="LevelRules.Exploration"/> alone what was
    /// ever seen; with neither everything. Without either rule the layer keeps no arrays and every query answers yes.</para>
    /// <para>Every source (a pool slot) leaves a stamp: the disc it adds to its tribe's counts (<see cref="Track"/>). Stamps,
    /// explored and for-good masks are saved; counts and the seen mask are rebuilt from the stamps on load, so a loaded match
    /// hashes as the one that was saved. No allocation per tick (stamp arrays grow with the pools, as their pages do).</para>
    /// </summary>
    public sealed class VisibilityLayer : IVisibilityView, IFogCheats, IStateHashable
    {
        private const int Tribes = TribeId.MaxTribes;
        private const int MaxStampSlots = 1 << 24; // an entity index has 24 bits
        private readonly MapMetrics _metrics;
        private readonly ushort[][] _counts;
        private readonly byte[] _seen;
        private readonly byte[] _explored;
        private readonly byte[] _forever;
        private readonly byte[] _partners = new byte[Tribes];
        private readonly ulong[][] _dirtyRows;
        private readonly SightStamp[][] _stamps;
        private byte _ignoresFog;

        /// <summary>A layer for a map of <paramref name="metrics"/> under <paramref name="rules"/>.</summary>
        public VisibilityLayer(MapMetrics metrics, LevelRules rules, int maxRadius)
        {
            if (!metrics.IsValid)
            {
                throw new ArgumentException("invalid map", nameof(metrics));
            }

            _metrics = metrics;
            ExplorationOn = (rules & LevelRules.Exploration) != 0;
            LineOfSightOn = (rules & LevelRules.LineOfSight) != 0;
            for (int t = 0; t < Tribes; t++)
            {
                _partners[t] = (byte)(1 << t);
            }

            if (!Enabled)
            {
                return;
            }

            Discs = new SightDiscs(Math.Max(1, maxRadius));
            _counts = new ushort[Tribes][];
            _dirtyRows = new ulong[Tribes][];
            int rowWords = (metrics.CellsPerSide + 63) >> 6;
            for (int t = 0; t < Tribes; t++)
            {
                _counts[t] = new ushort[metrics.CellCount];
                _dirtyRows[t] = new ulong[rowWords];
            }

            _stamps = new SightStamp[SightPools.Count][];
            for (int p = 0; p < SightPools.Count; p++)
            {
                _stamps[p] = Array.Empty<SightStamp>();
            }

            _seen = new byte[metrics.CellCount];
            _explored = new byte[metrics.CellCount];
            _forever = new byte[metrics.CellCount];
        }

        /// <summary>A layer with no fog: every query answers yes.</summary>
        public static VisibilityLayer Off(MapMetrics metrics) => new VisibilityLayer(metrics, LevelRules.None, 0);

        /// <summary>The black fog: unexplored land is hidden.</summary>
        public bool ExplorationOn { get; }

        /// <summary>The grey fog: outside the current sight other tribes' things are hidden.</summary>
        public bool LineOfSightOn { get; }

        /// <summary>Either rule is on (the layer keeps state).</summary>
        public bool Enabled => ExplorationOn || LineOfSightOn;

        /// <summary>Bumped by every change of a mask (for views that redraw on change).</summary>
        public int Version { get; private set; }

        /// <summary>The map the layer covers.</summary>
        public MapMetrics Metrics => _metrics;

        /// <summary>What each tribe remembers of the land out of its sight; null without the line-of-sight rule.</summary>
        public TribeMemories Memory { get; private set; }

        ITribeMemoryView IVisibilityView.Memory => Memory;

        /// <summary>Gives the tribes a memory of the land of <paramref name="heights"/> when the line-of-sight rule is on.</summary>
        internal void UseMemoryOf(Terrain.HeightLayer heights) => Memory = LineOfSightOn ? new TribeMemories(this, heights) : null;

        /// <summary>The tribes that see each cell now (the memory's scan; only while <see cref="Enabled"/>).</summary>
        internal ReadOnlySpan<byte> SeenCells => _seen;

        /// <summary>The tribes that have explored each cell (the memory's scan; only while <see cref="Enabled"/>).</summary>
        internal ReadOnlySpan<byte> ExploredCells => _explored;

        internal SightDiscs Discs { get; }

        /// <summary>The mask of the tribes that share sight with <paramref name="tribe"/> (itself included); 0 for neutral.</summary>
        public byte PartnersOf(TribeId tribe) => tribe.IsNeutral ? (byte)0 : _partners[tribe.Index];

        /// <summary>Tribes (bit raw − 1) that see cell <paramref name="cellIndex"/> now.</summary>
        public byte SeenMask(int cellIndex) => Enabled ? _seen[cellIndex] : byte.MaxValue;

        /// <summary>Tribes (bit raw − 1) that have explored cell <paramref name="cellIndex"/>.</summary>
        public byte ExploredMask(int cellIndex) => Enabled ? _explored[cellIndex] : byte.MaxValue;

        /// <summary>True when <paramref name="tribe"/> or a sight partner sees <paramref name="cellIndex"/> now (always without fog).</summary>
        public bool Sees(TribeId tribe, int cellIndex) => !Enabled || (!tribe.IsNeutral && (IgnoresFog(tribe) || (_seen[cellIndex] & _partners[tribe.Index]) != 0));

        /// <summary>True when <paramref name="tribe"/> or a sight partner has explored the cell (always without the exploration rule).</summary>
        public bool IsExplored(TribeId tribe, int cellIndex) =>
            !ExplorationOn || (!tribe.IsNeutral && (IgnoresFog(tribe) || (_explored[cellIndex] & _partners[tribe.Index]) != 0));

        /// <inheritdoc />
        public bool IsExplored(TribeId tribe, CellCoord cell) => IsExplored(tribe, _metrics.CellIndex(cell));

        /// <summary>
        /// Whether <paramref name="viewer"/> is shown another tribe's things on cell <paramref name="cellIndex"/>: seen now under the
        /// line-of-sight rule, explored under the exploration rule alone, always without fog. A neutral viewer (spectator) sees all.
        /// </summary>
        public bool IsShown(TribeId viewer, int cellIndex)
        {
            if (!Enabled || viewer.IsNeutral || IgnoresFog(viewer))
            {
                return true;
            }

            byte mask = _partners[viewer.Index];
            return LineOfSightOn ? (_seen[cellIndex] & mask) != 0 : (_explored[cellIndex] & mask) != 0;
        }

        /// <summary><see cref="IsShown(TribeId, int)"/> for a cell.</summary>
        public bool IsShown(TribeId viewer, CellCoord cell) => IsShown(viewer, _metrics.CellIndex(cell));

        /// <summary>True when <paramref name="tribe"/> ignores the fog (<see cref="IFogCheats"/>); its allies do not share it.</summary>
        public bool IgnoresFog(TribeId tribe) => !tribe.IsNeutral && (_ignoresFog & (1 << tribe.Index)) != 0;

        /// <inheritdoc />
        public void SetIgnoresFog(TribeId tribe, bool on)
        {
            if (!Enabled || tribe.IsNeutral || IgnoresFog(tribe) == on)
            {
                return;
            }

            _ignoresFog = on ? (byte)(_ignoresFog | (1 << tribe.Index)) : (byte)(_ignoresFog & ~(1 << tribe.Index));
            MarkTribeDirty(tribe.Index);
        }

        /// <summary>
        /// Recomputes who shares sight: tribes allied both ways. Returns true when it changed (the views must redraw).
        /// </summary>
        public bool RefreshPartners(ITribeRelationsView relations)
        {
            bool changed = false;
            for (int a = 0; a < Tribes; a++)
            {
                byte mask = (byte)(1 << a);
                TribeId ta = TribeId.FromIndex(a);
                for (int b = 0; b < Tribes; b++)
                {
                    TribeId tb = TribeId.FromIndex(b);
                    if (a != b && relations.IsAllied(ta, tb) && relations.IsAllied(tb, ta))
                    {
                        mask |= (byte)(1 << b);
                    }
                }

                if (_partners[a] != mask)
                {
                    _partners[a] = mask;
                    changed = true;
                }
            }

            if (changed && Enabled)
            {
                MarkAllDirty();
            }

            return changed;
        }

        /// <summary>
        /// Sets what the source in <paramref name="slot"/> of <paramref name="pool"/> (<see cref="SightPools"/>) sees: a disc of
        /// <paramref name="radius"/> cells round <paramref name="centreIndex"/> for tribe index <paramref name="tribe"/>; radius 0
        /// = nothing. Only a change touches the counts.
        /// </summary>
        internal void Track(int pool, int slot, int tribe, int centreIndex, int radius)
        {
            if (!Enabled)
            {
                return;
            }

            SightStamp[] stamps = _stamps[pool];
            if (slot >= stamps.Length)
            {
                if (radius <= 0)
                {
                    return;
                }

                stamps = Grow(pool, slot);
            }

            ref SightStamp stamp = ref stamps[slot];
            if (radius <= 0)
            {
                if (stamp.Radius != 0)
                {
                    Stamp(stamp.Tribe, stamp.Cell, stamp.Radius, -1);
                    stamp = default;
                }

                return;
            }

            radius = Math.Min(radius, Discs.MaxRadius);
            if (stamp.Radius == radius && stamp.Cell == centreIndex && stamp.Tribe == tribe)
            {
                return;
            }

            if (stamp.Radius != 0)
            {
                Stamp(stamp.Tribe, stamp.Cell, stamp.Radius, -1);
            }

            stamp.Cell = centreIndex;
            stamp.Radius = (byte)radius;
            stamp.Tribe = (byte)tribe;
            Stamp(tribe, centreIndex, radius, +1);
        }

        /// <summary>Slots of <paramref name="pool"/> that may hold a stamp.</summary>
        internal int StampCapacity(int pool) => Enabled ? _stamps[pool].Length : 0;

        private SightStamp[] Grow(int pool, int slot)
        {
            SightStamp[] old = _stamps[pool];
            int size = Math.Max(64, old.Length);
            while (size <= slot)
            {
                size <<= 1;
            }

            var grown = new SightStamp[size];
            old.CopyTo(grown, 0);
            _stamps[pool] = grown;
            return grown;
        }

        /// <summary>Adds (<paramref name="sign"/> +1) or removes (−1) a source of tribe index <paramref name="tribe"/> seeing a disc.</summary>
        private void Stamp(int tribe, int centreIndex, int radius, int sign)
        {
            ushort[] counts = _counts[tribe];
            byte bit = (byte)(1 << tribe);
            int cx = centreIndex & _metrics.CellMask;
            int cz = centreIndex >> _metrics.CellShift;
            int mask = _metrics.CellMask;
            int shift = _metrics.CellShift;
            ReadOnlySpan<int> disc = Discs.Offsets(radius);
            for (int i = 0; i < disc.Length; i++)
            {
                int x = (cx + SightDiscs.Dx(disc[i])) & mask;
                int z = (cz + SightDiscs.Dz(disc[i])) & mask;
                int index = x + (z << shift);
                if (sign > 0)
                {
                    if (counts[index]++ == 0)
                    {
                        Show(tribe, bit, index, z);
                    }
                }
                else if (counts[index] > 0 && --counts[index] == 0 && (_forever[index] & bit) == 0)
                {
                    _seen[index] &= (byte)~bit;
                    MarkDirty(tribe, z);
                }
            }
        }

        /// <summary>
        /// Explores a disc for the tribes of <paramref name="tribes"/> (bit raw − 1) and, with <paramref name="forever"/>,
        /// makes it seen for good.
        /// </summary>
        public void Reveal(byte tribes, CellCoord centre, int radius, bool forever)
        {
            if (!Enabled || tribes == 0)
            {
                return;
            }

            // Not from the disc table: a script or cheat may reveal more than the sources see (up to RadiusLimit).
            radius = Math.Max(0, Math.Min(radius, Populous.Data.Definitions.VisibilityRules.RadiusLimit));
            int r2 = radius * radius;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if ((dx * dx) + (dz * dz) > r2)
                    {
                        continue;
                    }

                    CellCoord cell = _metrics.WrapCell(centre.X + dx, centre.Z + dz);
                    RevealCell(tribes, _metrics.CellIndex(cell), cell.Z, forever);
                }
            }
        }

        private void RevealCell(byte tribes, int index, int row, bool forever)
        {
            for (int t = 0; t < Tribes; t++)
            {
                byte bit = (byte)(1 << t);
                if ((tribes & bit) == 0)
                {
                    continue;
                }

                if (forever && (_forever[index] & bit) == 0)
                {
                    _forever[index] |= bit;
                    Show(t, bit, index, row);
                }
                else if ((_explored[index] & bit) == 0)
                {
                    _explored[index] |= bit;
                    MarkDirty(t, row);
                }
            }
        }

        /// <summary>Explores the whole map for <paramref name="tribe"/> (the human shaman sees all; old saves).</summary>
        public void ExploreAll(TribeId tribe)
        {
            if (!Enabled || tribe.IsNeutral)
            {
                return;
            }

            byte bit = (byte)(1 << tribe.Index);
            for (int i = 0; i < _explored.Length; i++)
            {
                _explored[i] |= bit;
            }

            MarkTribeDirty(tribe.Index);
        }

        /// <summary>Makes the whole map seen for good by <paramref name="tribe"/> (a cheat, a script's "reveal all").</summary>
        public void RevealAll(TribeId tribe)
        {
            if (!Enabled || tribe.IsNeutral)
            {
                return;
            }

            byte bit = (byte)(1 << tribe.Index);
            for (int i = 0; i < _explored.Length; i++)
            {
                _forever[i] |= bit;
                _explored[i] |= bit;
                _seen[i] |= bit;
            }

            MarkTribeDirty(tribe.Index);
        }

        /// <summary>Forgets what <paramref name="tribe"/> explored and saw for good (a script's "hide all"); what it sees now stays.</summary>
        public void HideAll(TribeId tribe)
        {
            if (!Enabled || tribe.IsNeutral)
            {
                return;
            }

            int t = tribe.Index;
            byte bit = (byte)(1 << t);
            for (int i = 0; i < _explored.Length; i++)
            {
                _forever[i] &= (byte)~bit;
                if (_counts[t][i] == 0)
                {
                    _explored[i] &= (byte)~bit;
                    _seen[i] &= (byte)~bit;
                }
            }

            MarkTribeDirty(t);
        }

        /// <summary>Rebuilds counts and the seen mask from the stamps and the for-good mask (after a load).</summary>
        private void Restamp()
        {
            for (int t = 0; t < Tribes; t++)
            {
                Array.Clear(_counts[t], 0, _counts[t].Length);
            }

            for (int i = 0; i < _seen.Length; i++)
            {
                _seen[i] = _forever[i];
            }

            for (int p = 0; p < SightPools.Count; p++)
            {
                SightStamp[] stamps = _stamps[p];
                for (int slot = 0; slot < stamps.Length; slot++)
                {
                    if (stamps[slot].Radius != 0)
                    {
                        Stamp(stamps[slot].Tribe, stamps[slot].Cell, stamps[slot].Radius, +1);
                    }
                }
            }

            MarkAllDirty();
        }

        /// <summary>
        /// Moves the rows changed since the last call for the tribes of <paramref name="tribes"/> into <paramref name="rows"/>
        /// (one bit per row, OR-ed in) and clears them; false when none changed.
        /// </summary>
        public bool TakeDirtyRows(byte tribes, Span<ulong> rows)
        {
            if (!Enabled)
            {
                return false;
            }

            bool any = false;
            for (int t = 0; t < Tribes; t++)
            {
                if ((tribes & (1 << t)) == 0)
                {
                    continue;
                }

                ulong[] dirty = _dirtyRows[t];
                for (int w = 0; w < dirty.Length && w < rows.Length; w++)
                {
                    if (dirty[w] != 0)
                    {
                        rows[w] |= dirty[w];
                        dirty[w] = 0;
                        any = true;
                    }
                }
            }

            return any;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            if (!Enabled)
            {
                return;
            }

            hasher.Add(_explored);
            hasher.Add(_forever);
            hasher.Add(_seen);
            hasher.Add(_partners);
            hasher.Add(_ignoresFog);
            for (int p = 0; p < SightPools.Count; p++)
            {
                SightStamp[] stamps = _stamps[p];
                for (int slot = 0; slot < stamps.Length; slot++)
                {
                    if (stamps[slot].Radius != 0)
                    {
                        hasher.Add(slot);
                        hasher.Add(stamps[slot].Cell);
                        hasher.Add(stamps[slot].Radius | (stamps[slot].Tribe << 8));
                    }
                }
            }

            Memory?.AppendTo(ref hasher);
        }

        /// <summary>Writes the state (plan F17.3; counts and seen are rebuilt from the sources on load).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(Enabled);
            writer.AddBytes(_partners);
            writer.Add(_ignoresFog);
            if (!Enabled)
            {
                return;
            }

            writer.AddBytes(_explored);
            writer.AddBytes(_forever);
            for (int p = 0; p < SightPools.Count; p++)
            {
                SightStamp[] stamps = _stamps[p];
                writer.Add(stamps.Length);
                int count = 0;
                for (int slot = 0; slot < stamps.Length; slot++)
                {
                    count += stamps[slot].Radius != 0 ? 1 : 0;
                }

                writer.Add(count);
                for (int slot = 0; slot < stamps.Length; slot++)
                {
                    if (stamps[slot].Radius != 0)
                    {
                        writer.Add(slot);
                        writer.Add(stamps[slot].Cell);
                        writer.Add(stamps[slot].Radius);
                        writer.Add(stamps[slot].Tribe);
                    }
                }
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            bool saved = reader.ReadBool();
            ReadOnlySpan<byte> partners = reader.ReadBytes(_partners.Length);
            if (partners.Length != _partners.Length)
            {
                throw new StateFormatException("the saved sight partners are for another tribe count");
            }

            partners.CopyTo(_partners);
            _ignoresFog = reader.ReadByte();
            if (!saved)
            {
                if (Enabled)
                {
                    throw new StateFormatException("the save has no fog of war, the match has");
                }

                return;
            }

            if (!Enabled)
            {
                throw new StateFormatException("the save has a fog of war, the match has none");
            }

            Copy(reader.ReadBytes(_explored.Length), _explored);
            Copy(reader.ReadBytes(_forever.Length), _forever);
            for (int p = 0; p < SightPools.Count; p++)
            {
                int length = reader.ReadInt();
                int count = reader.ReadInt();
                if (length < 0 || count < 0 || count > length || length > MaxStampSlots)
                {
                    throw new StateFormatException("bad sight stamp count");
                }

                _stamps[p] = length == 0 ? Array.Empty<SightStamp>() : new SightStamp[length];

                for (int i = 0; i < count; i++)
                {
                    int slot = reader.ReadInt();
                    int cell = reader.ReadInt();
                    byte radius = reader.ReadByte();
                    byte tribe = reader.ReadByte();
                    if (slot < 0 || slot >= length || cell < 0 || cell >= _metrics.CellCount || radius == 0 || radius > Discs.MaxRadius
                        || tribe >= Tribes)
                    {
                        throw new StateFormatException("bad sight stamp");
                    }

                    _stamps[p][slot] = new SightStamp { Cell = cell, Radius = radius, Tribe = tribe };
                }
            }

            Restamp();
        }

        /// <summary>A save written before the fog existed: everything explored (nothing seen may become hidden).</summary>
        internal void ConvertFromNoFog()
        {
            if (!Enabled)
            {
                return;
            }

            for (int t = 0; t < Tribes; t++)
            {
                ExploreAll(TribeId.FromIndex(t));
            }

            for (int p = 0; p < SightPools.Count; p++)
            {
                _stamps[p] = Array.Empty<SightStamp>();
            }

            Restamp();
        }

        internal static void Copy(ReadOnlySpan<byte> from, byte[] to)
        {
            if (from.Length != to.Length)
            {
                throw new StateFormatException("the saved fog of war covers another map size");
            }

            from.CopyTo(to);
        }

        private void Show(int tribe, byte bit, int index, int row)
        {
            _seen[index] |= bit;
            _explored[index] |= bit;
            MarkDirty(tribe, row);
        }

        private void MarkDirty(int tribe, int row)
        {
            _dirtyRows[tribe][row >> 6] |= 1UL << (row & 63);
            Version++;
        }

        private void MarkTribeDirty(int tribe)
        {
            ulong[] dirty = _dirtyRows[tribe];
            for (int w = 0; w < dirty.Length; w++)
            {
                dirty[w] = ulong.MaxValue;
            }

            Version++;
        }

        private void MarkAllDirty()
        {
            for (int t = 0; t < Tribes; t++)
            {
                MarkTribeDirty(t);
            }
        }
    }

    /// <summary>The pools whose slots are sight sources (index into the layer's stamps).</summary>
    internal static class SightPools
    {
        public const int Units = 0;
        public const int Buildings = 1;
        public const int Vehicles = 2;
        public const int Count = 3;
    }

    /// <summary>What one source adds to its tribe's counts: a disc of <see cref="Radius"/> (0 = none) round <see cref="Cell"/>.</summary>
    internal struct SightStamp
    {
        public int Cell;
        public byte Radius;
        public byte Tribe;
    }
}
