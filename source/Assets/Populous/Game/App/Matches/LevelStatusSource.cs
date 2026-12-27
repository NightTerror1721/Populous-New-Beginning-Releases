using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.UI.Hud;
using Populous.UI.Slots.Sources;

namespace Populous.App.Matches
{
    /// <summary>The level status of the match on screen: its <see cref="MatchTally"/>, its clock and its result.</summary>
    public sealed class LevelStatusSource : ILevelStatus
    {
        private readonly IWorldView _world;
        private readonly MatchTally _tally;
        private readonly Func<int> _result;
        private readonly Func<int, string> _spellIcon;
        private long _endTick = -1;

        /// <summary>The status of <paramref name="world"/>; <paramref name="result"/>: 1 won, −1 lost, 0 on going.</summary>
        public LevelStatusSource(IWorldView world, MatchTally tally, string levelName, Func<int> result, Func<int, string> spellIcon)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _tally = tally ?? throw new ArgumentNullException(nameof(tally));
            _result = result;
            _spellIcon = spellIcon;
            LevelName = levelName;
            Finds = CountOf(tally.LevelSpells) + CountOf(tally.LevelBuildings);
        }

        /// <inheritdoc/>
        public int Version => _tally.Changes;

        /// <inheritdoc/>
        public string LevelName { get; }

        /// <inheritdoc/>
        public int Result => _result != null ? _result() : 0;

        /// <inheritdoc/>
        public long Seconds
        {
            get
            {
                if (Result == 0)
                {
                    _endTick = -1;
                }
                else if (_endTick < 0)
                {
                    _endTick = _world.Tick; // the time of the end
                }

                return (_endTick < 0 ? _world.Tick : _endTick) / Math.Max(1, _world.Rate.TicksPerSecond);
            }
        }

        /// <inheritdoc/>
        public int Finds { get; }

        /// <inheritdoc/>
        public int Count(TribeId tribe, int row) => _tally.Count(tribe, (TallyRow)row);

        /// <inheritdoc/>
        public int Found(TribeId tribe, string[] icons)
        {
            int count = 0;
            ReadOnlySpan<bool> spells = _tally.LevelSpells;
            for (int s = 0; s < spells.Length && count < icons.Length; s++)
            {
                if (spells[s] && _tally.FoundSpell(tribe, s))
                {
                    icons[count++] = _spellIcon?.Invoke(s);
                }
            }

            ReadOnlySpan<bool> buildings = _tally.LevelBuildings;
            IReadOnlyList<BuildingDefinition> definitions = _world.Definitions.Source.Buildings;
            for (int b = 0; b < buildings.Length && count < icons.Length; b++)
            {
                if (buildings[b] && _tally.FoundBuilding(tribe, b))
                {
                    icons[count++] = BuildingSlotSource.IconName(definitions[b].Id, "available");
                }
            }

            return count;
        }

        private static int CountOf(ReadOnlySpan<bool> flags)
        {
            int count = 0;
            foreach (bool flag in flags)
            {
                count += flag ? 1 : 0;
            }

            return count;
        }
    }
}
