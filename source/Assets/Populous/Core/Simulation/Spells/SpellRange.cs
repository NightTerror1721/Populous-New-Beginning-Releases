using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// The casting range of a shaman as the original computes it (1.5 the same): the altitude bands
    /// <c>ALT_BAND_0…7_SPELL_INCR</c> are held in 1/256 units, <c>(v &lt;&lt; 8) / 100</c> as constant.dat loads them (in the
    /// original: 80 … 150 % → 204, 230, 256, 281, 307, 332, 358, 384); the band of her height (h &gt;&gt; 7, 0 … 7) is
    /// interpolated toward the next one over 128 height units (the last band held); range = (scale × spell range) &gt;&gt; 8;
    /// on a finished drum tower r + r/3. A point is in range while <c>floor(isqrt(dx² + dz²)) ≤ r</c> (wrapped deltas). Reads
    /// only <see cref="IWorldView"/>, so the cast (simulation) and the range ring / cast cursor (presentation) share it.
    /// </summary>
    public static class SpellRange
    {
        /// <summary>Height units per altitude band (h &gt;&gt; 7).</summary>
        public const int BandHeight = 128;

        /// <summary>The range of <paramref name="spell"/> for <paramref name="shaman"/>, world units (0 when she is not alive).</summary>
        public static int Of(IWorldView world, EntityId shaman, int spell)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            EntityPoolView<UnitData> units = world.Entities.Units;
            if ((uint)spell >= (uint)world.Definitions.Source.Spells.Count || !units.TryRead(shaman, out int slot))
            {
                return 0;
            }

            ref readonly UnitData unit = ref units.Read(slot);
            return Compute(world.Definitions.Source.Spells[spell].Range, world.Definitions.Rules.AltitudeRangeBonusPercent, unit.Transform.Altitude,
                OnTower(world, in unit), world.Definitions.Source.SpellRules.TowerRangePercent);
        }

        /// <summary>
        /// The range of the tribe's spell around its living shaman (for the range ring and the cast cursor): false when the
        /// tribe has no shaman.
        /// </summary>
        public static bool TryOf(IWorldView world, TribeId tribe, int spell, out WorldCoord centre, out int range)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            EntityId shaman = world.ShamanLife.ShamanOf(tribe);
            if (shaman.IsNone || !world.Entities.Units.TryRead(shaman, out int slot))
            {
                centre = default;
                range = 0;
                return false;
            }

            centre = world.Entities.Units.Read(slot).Transform.Position;
            range = Of(world, shaman, spell);
            return true;
        }

        /// <summary>
        /// The range for a spell range, the altitude bands (percents as in the rules), a height and the tower.
        /// </summary>
        public static int Compute(int spellRange, IReadOnlyList<int> bandPercents, int altitude, bool onTower, int towerPercent)
        {
            long range = ((long)BandScale(bandPercents, altitude) * spellRange) >> 8;
            if (onTower)
            {
                range += TowerBonus(range, towerPercent);
            }

            return (int)Math.Max(0, Math.Min(int.MaxValue, range));
        }

        /// <summary>A rules percent as the original holds it: <c>(v &lt;&lt; 8) / 100</c>, 1/256 units.</summary>
        public static int Scale256(int percent) => (percent << 8) / 100;

        /// <summary>
        /// The altitude scale of a height, 1/256 units: band = h &gt;&gt; 7 (heights below 0 count as 0), interpolated toward the next
        /// band as <c>T[b] + ((((h − b·128)·256) &gt;&gt; 7) · (T[b+1] − T[b]) &gt;&gt; 8)</c>, the last band held. 256 without bands.
        /// </summary>
        public static int BandScale(IReadOnlyList<int> bandPercents, int altitude)
        {
            if (bandPercents == null || bandPercents.Count == 0)
            {
                return 256;
            }

            int h = Math.Max(0, altitude);
            int last = bandPercents.Count - 1;
            int band = Math.Min(last, h >> 7);
            int low = Scale256(bandPercents[band]);
            if (band >= last)
            {
                return low;
            }

            int high = Scale256(bandPercents[band + 1]);
            int fraction = ((h - (band * BandHeight)) * 256) >> 7;
            return low + ((fraction * (high - low)) >> 8);
        }

        /// <summary>
        /// The drum tower's extra range: the original's r / 3. The rules keep it as a percent: the bonus is r × (percent − 100)
        /// / 99, which is exactly ⌊r / 3⌋ for the original's 133 (none at 100 or below).
        /// </summary>
        public static long TowerBonus(long range, int towerPercent) => towerPercent <= 100 ? 0 : range * (towerPercent - 100) / 99;

        /// <summary>True when <paramref name="target"/> is within <paramref name="range"/> of <paramref name="centre"/>: ⌊√(dx² + dz²)⌋ ≤ r, wrapped.</summary>
        public static bool Contains(MapMetrics metrics, WorldCoord centre, int range, WorldCoord target)
        {
            if (range < 0)
            {
                return false;
            }

            return range >= metrics.WorldUnits || metrics.DistanceUnits(centre, target) <= range;
        }

        /// <summary>
        /// True when the target is within the shaman's range (the both-ends test of the Land bridge, is only made in the
        /// original's no-shaman mode, which is not modelled).
        /// </summary>
        public static bool InRange(IWorldView world, EntityId shaman, int spell, WorldCoord target)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            if (!world.Entities.Units.TryRead(shaman, out int slot))
            {
                return false;
            }

            return Contains(world.Map.Metrics, world.Entities.Units.Read(slot).Transform.Position, Of(world, shaman, spell), target);
        }

        // the thing on her cell is a finished drum tower (ours: she is inside, or stands on the footprint of, an active
        // garrison building).
        internal static bool OnTower(IWorldView world, in UnitData unit)
        {
            EntityId building = unit.Inside;
            if (building.IsNone && world.Footprints.TryGetBuilding(world.Map.Metrics.CellOf(unit.Transform.Position), out int footprint))
            {
                building = world.Entities.Buildings.IdAt(footprint);
            }

            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.TryRead(building, out int slot))
            {
                return false;
            }

            ref readonly BuildingData data = ref world.Entities.Buildings.Read(slot);
            return data.Phase == BuildingPhase.Active && (world.Definitions.Building(data.Definition).Definition.Roles & BuildingRoles.Garrison) != 0;
        }
    }
}
