using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Data.Scripts;

namespace Populous.App.Viewer
{
    /// <summary>
    /// A development aid of the viewer (plan F5.6 step 5): a copy of a level with many extra braves standing on its
    /// land, to measure the cost of drawing people. Never saved; the match it plays is not a campaign match.
    /// </summary>
    public static class StressLevel
    {
        /// <summary>Added to the level's id.</summary>
        public const string IdSuffix = "-stress";

        /// <summary>
        /// The level with <paramref name="people"/> more braves on random land cells (one at most per cell, owners cycling
        /// through the level's tribes, random headings). Fewer are added when the land has fewer cells. The copy's id ends in <see cref="IdSuffix"/>.
        /// </summary>
        public static LevelDefinition WithPeople(LevelDefinition level, int people, int seed)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            int side = level.Heights.Side;
            ReadOnlySpan<ushort> heights = level.Heights.Values;
            var land = new List<int>();
            for (int i = 0; i < heights.Length; i++)
            {
                if (heights[i] > 0)
                {
                    land.Add(i);
                }
            }

            var random = new Random(seed);
            var placements = new List<LevelPlacement>(level.Placements);
            int count = Math.Min(people, land.Count);
            for (int n = 0; n < count; n++)
            {
                int pick = random.Next(n, land.Count);
                (land[n], land[pick]) = (land[pick], land[n]);
                int x = land[n] % side;
                int z = land[n] / side;
                TribeId owner = level.Tribes.Count > 0 ? level.Tribes[n % level.Tribes.Count].Id : TribeId.Neutral;
                var position = WorldCoord.FromUnits((x * 512) + 256, (z * 512) + 256);
                placements.Add(new LevelPlacement(EntityKind.Unit, "brave", owner, position, Angle.FromSteps(random.Next(2048)), 0,
                    null, ScriptRef.None));
            }

            // Its own id, so a replay recorded on it is never taken for the real level.
            return new LevelDefinition(level.Id + IdSuffix, level.Name + " + " + count + " braves", level.Description, level.World,
                level.TimeBase, level.Heights, level.Tribes, level.Camera, level.NoAccessCells, placements, level.Markers,
                level.Availability, level.Rules, level.Triggers, level.Scripts, level.Source, level.ModelSet);
        }
    }
}
