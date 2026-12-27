using System;
using Populous.AI.Saving;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// The per-tribe part of the map analysis (plan F15.4): approaches to the base and the best build spots per building,
    /// kept by <see cref="MapAnalysisModule"/>. Read only for everyone else.
    /// </summary>
    public sealed class TribeMapFacts : IStateHashable
    {
        /// <summary>Approaches kept at most.</summary>
        public const int MaxApproaches = 16;

        /// <summary>Spots kept per building.</summary>
        public const int SpotsPerBuilding = 4;

        private readonly Approach[] _approaches = new Approach[MaxApproaches];
        private readonly BuildSpot[] _spots;
        private readonly int[] _spotCount;

        /// <summary>Facts for <paramref name="buildings"/> building definitions.</summary>
        public TribeMapFacts(int buildings)
        {
            BuildingCount = Math.Max(0, buildings);
            _spots = new BuildSpot[BuildingCount * SpotsPerBuilding];
            _spotCount = new int[BuildingCount];
        }

        /// <summary>Building definitions.</summary>
        public int BuildingCount { get; }

        /// <summary>The base centre the facts were made for.</summary>
        public WorldCoord BaseCentre { get; internal set; }

        /// <summary>The map version the approaches were made from (0: none yet).</summary>
        public int MapVersion { get; internal set; }

        /// <summary>Number of approaches.</summary>
        public int ApproachCount { get; internal set; }

        /// <summary>Approach <paramref name="index"/>.</summary>
        public ref readonly Approach ApproachAt(int index) => ref _approaches[index];

        /// <summary>Spots known for <paramref name="building"/> (best first).</summary>
        public int SpotCount(int building) => building >= 0 && building < BuildingCount ? _spotCount[building] : 0;

        /// <summary>Spot <paramref name="index"/> of <paramref name="building"/> (0 = best).</summary>
        public ref readonly BuildSpot SpotAt(int building, int index) => ref _spots[(building * SpotsPerBuilding) + index];

        /// <summary>The best spot for <paramref name="building"/>, if any.</summary>
        public bool TryBestSpot(int building, out BuildSpot spot)
        {
            if (SpotCount(building) == 0)
            {
                spot = default;
                return false;
            }

            spot = _spots[building * SpotsPerBuilding];
            return true;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(MapVersion);
            hasher.Add(BaseCentre.RawX);
            hasher.Add(BaseCentre.RawZ);
            hasher.Add(ApproachCount);
            for (int i = 0; i < ApproachCount; i++)
            {
                hasher.Add((int)_approaches[i].Domain);
                hasher.Add(_approaches[i].Enemy.Raw);
                hasher.Add(_approaches[i].Entry.RawX);
                hasher.Add(_approaches[i].Entry.RawZ);
            }

            for (int b = 0; b < BuildingCount; b++)
            {
                hasher.Add(_spotCount[b]);
                for (int i = 0; i < _spotCount[b]; i++)
                {
                    ref readonly BuildSpot spot = ref _spots[(b * SpotsPerBuilding) + i];
                    hasher.Add(spot.Anchor.X);
                    hasher.Add(spot.Anchor.Z);
                    hasher.Add(spot.Score);
                }
            }
        }

        internal ref Approach EditApproach(int index) => ref _approaches[index];

        // Replaces the spots of every building with `source` (a finished scan).
        internal void CopySpotsFrom(BuildSpot[] source, int[] counts)
        {
            Array.Copy(source, _spots, _spots.Length);
            Array.Copy(counts, _spotCount, _spotCount.Length);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_approaches.Length);
            for (int i = 0; i < _approaches.Length; i++)
            {
                writer.Add(_approaches[i]);
            }

            writer.Add(_spots.Length);
            for (int i = 0; i < _spots.Length; i++)
            {
                writer.Add(_spots[i]);
            }

            writer.AddArray(_spotCount);
            // not saved, fixed at build: BuildingCount
            writer.Add(BaseCentre);
            writer.Add(MapVersion);
            writer.Add(ApproachCount);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_approaches.Length);
            for (int i = 0; i < _approaches.Length; i++)
            {
                _approaches[i] = reader.ReadApproach();
            }

            int savedSpots = reader.ReadColumns(_spots.Length, 1); // per building: fewer when content was added since the save
            for (int i = 0; i < savedSpots; i++)
            {
                _spots[i] = reader.ReadBuildSpot();
            }

            reader.ReadRows(_spotCount.AsSpan(), 1); // fewer buildings when content was added since the save
            BaseCentre = reader.ReadWorldCoord();
            MapVersion = reader.ReadInt();
            ApproachCount = reader.ReadInt();
        }
    }
}
