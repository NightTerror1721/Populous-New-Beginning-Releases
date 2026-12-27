using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The shape of the tribe's base (plan F15.5, design module <c>base</c>): its centre, how far it builds, the side it grows
    /// to, the main tower cell and the defence radius. The Base manager keeps it; the other managers place things inside it.
    /// </summary>
    public sealed class BaseLayout : IStateHashable
    {
        /// <summary>Length of <see cref="SideX"/>/<see cref="SideZ"/> (a unit vector scaled by this).</summary>
        public const int SideScale = 64;

        /// <summary>True once a centre is known (the tribe has a building, its reincarnation site or its shaman).</summary>
        public bool HasCentre { get; internal set; }

        /// <summary>The centre.</summary>
        public WorldCoord Centre { get; internal set; }

        /// <summary>Build radius in cells: <c>minRadius + population / 10</c>, at most <c>maxRadius</c>.</summary>
        public int BuildRadius { get; internal set; }

        /// <summary>Defence radius in cells: build radius + <c>defenceMargin</c>.</summary>
        public int DefenceRadius { get; internal set; }

        /// <summary>Growth direction X (scaled by <see cref="SideScale"/>; 0, 0 = no preference).</summary>
        public int SideX { get; internal set; }

        /// <summary>Growth direction Z (scaled by <see cref="SideScale"/>).</summary>
        public int SideZ { get; internal set; }

        /// <summary>True when a main tower cell was found.</summary>
        public bool HasMainTower { get; internal set; }

        /// <summary>The main tower cell: rally point and the shaman's spell platform.</summary>
        public CellCoord MainTower { get; internal set; }

        /// <summary>AI turn of the last update.</summary>
        public long Turn { get; internal set; } = long.MinValue;

        /// <summary>
        /// Cells added to the build radius because Construction found no spot (the base expands; <see cref="Expand"/>), up to
        /// <c>maxRadius</c>.
        /// </summary>
        public int Expansion { get; internal set; }

        /// <summary>
        /// Widens the build (and defence) radius by <paramref name="cells"/> when below <paramref name="maxRadius"/>: Construction
        /// found no spot inside it. False when already at the maximum.
        /// </summary>
        public bool Expand(int cells, int maxRadius, int defenceMargin)
        {
            if (BuildRadius >= maxRadius)
            {
                return false;
            }

            int grown = System.Math.Min(maxRadius, BuildRadius + cells) - BuildRadius;
            Expansion += grown;
            BuildRadius += grown;
            DefenceRadius = BuildRadius + defenceMargin;
            return true;
        }

        /// <summary>
        /// True while a level or script holds the centre (<see cref="FixCentre"/>): the AI never moves it.
        /// </summary>
        public bool CentreFixed { get; private set; }

        /// <summary>True when the Base manager chose a start centre away from the natural one (a better place nearby).</summary>
        public bool HasStartCentre { get; internal set; }

        /// <summary>True while the Base manager still looks for a start centre: Construction waits (a few thinks at the start).</summary>
        public bool StartPending { get; internal set; } = true;

        /// <summary>The start centre the Base manager chose (<see cref="HasStartCentre"/>); held until the base has grown there.</summary>
        public WorldCoord StartCentre { get; internal set; }

        /// <summary>
        /// Fixes the centre at <paramref name="centre"/> (a level or a script, e.g. <c>ai.base.centre = pos</c>): the AI keeps it
        /// until <see cref="ReleaseCentre"/>; a centre out of reach of the tribe's buildings starts with a tower there.
        /// </summary>
        public void FixCentre(WorldCoord centre)
        {
            CentreFixed = true;
            HasCentre = true;
            Centre = centre;
            Turn = long.MinValue; // the Base manager redoes the radius, side and main tower at its next think
        }

        /// <summary>Gives the centre back to the AI (it picks it again from the buildings, the site or the shaman).</summary>
        public void ReleaseCentre()
        {
            CentreFixed = false;
            Turn = long.MinValue;
        }

        /// <summary>Outposts kept at once (<see cref="AddOutpost"/>).</summary>
        public const int MaxOutposts = 8;

        /// <summary>Cells round an outpost that count as base (its huts and builders), Construction builds within it.</summary>
        public const int OutpostCells = 8;

        private readonly CellCoord[] _outposts = new CellCoord[MaxOutposts];

        /// <summary>
        /// Outposts: towers Construction placed out at the frontier to grow the base (expansion as a standing goal); the area
        /// round each counts as base for building and for the base's people.
        /// </summary>
        public int OutpostCount { get; private set; }

        /// <summary>Outpost <paramref name="index"/>'s tower cell.</summary>
        public CellCoord OutpostAt(int index) => _outposts[index];

        /// <summary>Adds an outpost; false when <see cref="MaxOutposts"/> are kept.</summary>
        public bool AddOutpost(CellCoord cell)
        {
            if (OutpostCount >= MaxOutposts)
            {
                return false;
            }

            _outposts[OutpostCount++] = cell;
            return true;
        }

        /// <summary>Drops outpost <paramref name="index"/> (its tower is gone).</summary>
        public void RemoveOutpost(int index)
        {
            _outposts[index] = _outposts[--OutpostCount];
        }

        /// <summary>
        /// The reincarnation site as a standing hub of the base (<c>buildAtSite</c>): buildings may go within
        /// <see cref="SiteHubCells"/> of it wherever the centre is, and that area counts as base.
        /// </summary>
        public bool HasSiteHub { get; internal set; }

        /// <summary>The site hub's cell (<see cref="HasSiteHub"/>).</summary>
        public CellCoord SiteHub { get; internal set; }

        /// <summary>Cells round <see cref="SiteHub"/> that count as base (<c>siteBuildCells</c>).</summary>
        public int SiteHubCells { get; internal set; }

        /// <summary>True when the base has high ground for a watch tower (<c>watchTower</c>).</summary>
        public bool HasWatchTower { get; internal set; }

        /// <summary>The watch tower cell: the highest walkable cell within the build radius, above the centre's band.</summary>
        public CellCoord WatchTower { get; internal set; }

        /// <summary>Most build zones at once.</summary>
        public const int MaxZones = 8;

        /// <summary>Largest build zone radius, in cells.</summary>
        public const int MaxZoneCells = 32;

        private readonly AiBuildZoneSpec[] _zones = new AiBuildZoneSpec[MaxZones];
        private readonly int[] _zoneIds = new int[MaxZones];
        private int _nextZoneId = 1;

        /// <summary>Build zones in use.</summary>
        public int ZoneCount { get; private set; }

        /// <summary>Zone <paramref name="index"/> (0 … <see cref="ZoneCount"/> − 1).</summary>
        public ref readonly AiBuildZoneSpec ZoneAt(int index) => ref _zones[index];

        /// <summary>The id of zone <paramref name="index"/>.</summary>
        public int ZoneIdAt(int index) => _zoneIds[index];

        /// <summary>Adds a build zone; its id (1+), 0 when the radius is out of range or all MaxZones are in use.</summary>
        public int AddZone(in AiBuildZoneSpec spec)
        {
            if (ZoneCount >= MaxZones || spec.RadiusCells < 1 || spec.RadiusCells > MaxZoneCells
                || (spec.Kind != AiBuildZoneKind.Forbid && spec.Kind != AiBuildZoneKind.Prefer))
            {
                return 0;
            }

            _zones[ZoneCount] = spec;
            _zoneIds[ZoneCount] = _nextZoneId++;
            ZoneCount++;
            return _zoneIds[ZoneCount - 1];
        }

        /// <summary>Removes zone <paramref name="id"/>; false when there is none.</summary>
        public bool RemoveZone(int id)
        {
            for (int i = 0; i < ZoneCount; i++)
            {
                if (_zoneIds[i] == id)
                {
                    for (int j = i + 1; j < ZoneCount; j++)
                    {
                        _zones[j - 1] = _zones[j];
                        _zoneIds[j - 1] = _zoneIds[j];
                    }

                    ZoneCount--;
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when <paramref name="cell"/> lies in a Prefer zone.</summary>
        public bool IsPreferred(MapMetrics metrics, CellCoord cell)
        {
            for (int i = 0; i < ZoneCount; i++)
            {
                if (_zones[i].Kind == AiBuildZoneKind.Prefer
                    && metrics.IsWithinUnits(metrics.CellCenter(_zones[i].Cell), metrics.CellCenter(cell), _zones[i].RadiusCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when a body of <paramref name="radiusCells"/> at <paramref name="cell"/> reaches into a Forbid zone.</summary>
        public bool IsForbidden(MapMetrics metrics, CellCoord cell, int radiusCells)
        {
            for (int i = 0; i < ZoneCount; i++)
            {
                if (_zones[i].Kind == AiBuildZoneKind.Forbid
                    && metrics.IsWithinUnits(metrics.CellCenter(_zones[i].Cell), metrics.CellCenter(cell), (_zones[i].RadiusCells + radiusCells) * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when <paramref name="position"/> is in the base: within the defence radius, near an outpost or the site hub.</summary>
        public bool IsInBase(MapMetrics metrics, WorldCoord position)
        {
            if (IsWithin(metrics, position, DefenceRadius))
            {
                return true;
            }

            if (HasSiteHub && metrics.IsWithinUnits(metrics.CellCenter(SiteHub), position, SiteHubCells * MapMetrics.UnitsPerCell))
            {
                return true;
            }

            for (int i = 0; i < OutpostCount; i++)
            {
                if (metrics.IsWithinUnits(metrics.CellCenter(_outposts[i]), position, OutpostCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when <paramref name="position"/> lies within <paramref name="radiusCells"/> of the centre.</summary>
        public bool IsWithin(MapMetrics metrics, WorldCoord position, int radiusCells) =>
            HasCentre && metrics.IsWithinUnits(Centre, position, radiusCells * MapMetrics.UnitsPerCell);

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(HasCentre);
            hasher.Add(Centre.RawX);
            hasher.Add(Centre.RawZ);
            hasher.Add(BuildRadius);
            hasher.Add(DefenceRadius);
            hasher.Add(SideX);
            hasher.Add(SideZ);
            hasher.Add(HasMainTower);
            hasher.Add(MainTower.X);
            hasher.Add(MainTower.Z);
            hasher.Add(Turn);
            hasher.Add(Expansion);
            hasher.Add(CentreFixed);
            hasher.Add(HasStartCentre);
            hasher.Add(StartPending);
            hasher.Add(StartCentre.RawX);
            hasher.Add(StartCentre.RawZ);
            hasher.Add(HasSiteHub);
            hasher.Add(SiteHub.X);
            hasher.Add(SiteHub.Z);
            hasher.Add(SiteHubCells);
            hasher.Add(HasWatchTower);
            hasher.Add(WatchTower.X);
            hasher.Add(WatchTower.Z);
            if (ZoneCount > 0)
            {
                hasher.Add(ZoneCount);
                hasher.Add(_nextZoneId);
                for (int i = 0; i < ZoneCount; i++)
                {
                    hasher.Add(_zoneIds[i]);
                    hasher.Add(_zones[i].Cell.X);
                    hasher.Add(_zones[i].Cell.Z);
                    hasher.Add(_zones[i].RadiusCells);
                    hasher.Add((int)_zones[i].Kind);
                }
            }

            hasher.Add(OutpostCount);
            for (int i = 0; i < OutpostCount; i++)
            {
                hasher.Add(_outposts[i].X);
                hasher.Add(_outposts[i].Z);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(HasCentre);
            writer.Add(Centre);
            writer.Add(BuildRadius);
            writer.Add(DefenceRadius);
            writer.Add(SideX);
            writer.Add(SideZ);
            writer.Add(HasMainTower);
            writer.Add(MainTower);
            writer.Add(Turn);
            writer.Add(Expansion);
            writer.Add(CentreFixed);
            writer.Add(HasStartCentre);
            writer.Add(StartPending);
            writer.Add(StartCentre);
            writer.AddArray(_outposts);
            writer.Add(OutpostCount);
            writer.Add(HasSiteHub);
            writer.Add(SiteHub);
            writer.Add(SiteHubCells);
            writer.Add(HasWatchTower);
            writer.Add(WatchTower);
            writer.Add(_zones.Length);
            for (int i = 0; i < _zones.Length; i++)
            {
                _zones[i].WriteState(writer);
            }

            writer.AddArray(_zoneIds);
            writer.Add(_nextZoneId);
            writer.Add(ZoneCount);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            HasCentre = reader.ReadBool();
            Centre = reader.ReadWorldCoord();
            BuildRadius = reader.ReadInt();
            DefenceRadius = reader.ReadInt();
            SideX = reader.ReadInt();
            SideZ = reader.ReadInt();
            HasMainTower = reader.ReadBool();
            MainTower = reader.ReadCellCoord();
            Turn = reader.ReadLong();
            Expansion = reader.ReadInt();
            CentreFixed = reader.ReadBool();
            HasStartCentre = reader.ReadBool();
            StartPending = reader.ReadBool();
            StartCentre = reader.ReadWorldCoord();
            reader.ReadArray(_outposts.AsSpan());
            OutpostCount = reader.ReadInt();
            HasSiteHub = reader.ReadBool();
            SiteHub = reader.ReadCellCoord();
            SiteHubCells = reader.ReadInt();
            HasWatchTower = reader.ReadBool();
            WatchTower = reader.ReadCellCoord();
            reader.ExpectCount(_zones.Length);
            for (int i = 0; i < _zones.Length; i++)
            {
                _zones[i].ReadState(reader);
            }

            reader.ReadArray(_zoneIds.AsSpan());
            _nextZoneId = reader.ReadInt();
            ZoneCount = reader.ReadInt();
        }
    }
}
