using System;
using Populous.Audio.Spatial;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Audio;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Audio.Ambience
{
    /// <summary>
    /// Counts the near half of the view for the ambience (plan F14.7, D14): the cells of a rectangle from the camera focus back
    /// towards the camera (<c>area.behind</c> deep, <c>2 · area.halfWidth</c> wide) by kind (sea: a cell whose four corners are
    /// at height 0; high land above <c>highLand</c>; else low land), the trees standing on them, and whether a shielded unit is
    /// within hearing of the listener. The original counts the drawn cells nearer than the middle depth; the rectangle stands
    /// in for it [P].
    /// </summary>
    public sealed class AmbienceSampler : IAmbienceSource
    {
        private readonly AmbienceRules _rules;
        private IWorldView _world;
        private int _shield = -1;

        /// <summary>A sampler with <paramref name="rules"/>' area.</summary>
        public AmbienceSampler(AmbienceRules rules) => _rules = rules ?? throw new ArgumentNullException(nameof(rules));

        /// <summary>The camera focus (the screen centre on the ground).</summary>
        public WorldCoord Focus { get; set; }

        /// <summary>The camera heading.</summary>
        public Angle Heading { get; set; }

        /// <summary>The listener point (shielded units are heard within <see cref="Range"/> of it).</summary>
        public WorldCoord Listener { get; set; }

        /// <summary>Hearing range, world units.</summary>
        public int Range { get; set; } = 12288;

        /// <summary>What the fog of war lets be heard; null = everything.</summary>
        public SoundSight Sight { get; set; }

        /// <summary>Reads <paramref name="world"/> from now on (null = nothing).</summary>
        public void Bind(IWorldView world)
        {
            _world = world;
            _shield = -1;
            if (world == null || _rules.ShieldStatus == null)
            {
                return;
            }

            var statuses = world.Definitions.Content.Statuses;
            for (int i = 0; i < statuses.Count; i++)
            {
                if (statuses[i].Id == _rules.ShieldStatus)
                {
                    _shield = i;
                    break;
                }
            }
        }

        /// <inheritdoc />
        public AmbienceCounts Count()
        {
            if (_world == null)
            {
                return default;
            }

            MapGrid map = _world.Map;
            MapMetrics metrics = map.Metrics;
            double radians = Heading.Steps * (2 * Math.PI / Angle.StepsPerTurn);
            double fx = Math.Sin(radians);
            double fz = Math.Cos(radians);
            CellCoord centre = metrics.CellOf(Focus);
            int cx = centre.X;
            int cz = centre.Z;
            int total = 0;
            int sea = 0;
            int low = 0;
            int high = 0;
            int trees = 0;
            for (int d = 0; d < _rules.Behind; d++)
            {
                for (int w = -_rules.HalfWidth; w < _rules.HalfWidth; w++)
                {
                    // back along the heading d cells, then w cells to the right ((cos, −sin) is the heading's right)
                    int x = cx + (int)Math.Round((-fx * d) + (fz * w));
                    int z = cz + (int)Math.Round((-fz * d) - (fx * w));
                    CellCoord cell = metrics.WrapCell(x, z);
                    total++;
                    int h = Corner(map, cell.X, cell.Z);
                    int top = Math.Max(Math.Max(h, Corner(map, cell.X + 1, cell.Z)), Math.Max(Corner(map, cell.X, cell.Z + 1), Corner(map, cell.X + 1, cell.Z + 1)));
                    if (top == 0)
                    {
                        sea++;
                        continue;
                    }

                    // The original: sea is the cell's shore flag (≈ all corners at 0), high land the cell's own height (its
                    // first corner)
                    if (h > _rules.HighLand)
                    {
                        high++;
                    }
                    else
                    {
                        low++;
                    }

                    trees += TreesAt(metrics.CellIndex(cell));
                }
            }

            return new AmbienceCounts(total, sea, low, high, trees, Shielded(metrics));
        }

        private static int Corner(MapGrid map, int x, int z) => map.Heights[x & map.Metrics.CellMask, z & map.Metrics.CellMask];

        private int TreesAt(int cellIndex)
        {
            int count = 0;
            IEntityView entities = _world.Entities;
            for (int s = entities.FirstSceneryAt(cellIndex); s >= 0; s = entities.NextSceneryAt(s))
            {
                if ((_world.Definitions.Scenery(entities.Scenery.Read(s).Definition).Roles & SceneryRoles.Tree) != 0)
                {
                    count++;
                }
            }

            return count;
        }

        // The original counts the shielded things drawn with a gain; only "any" matters, so the first one ends the search.
        private int Shielded(in MapMetrics metrics)
        {
            if (_shield < 0)
            {
                return 0;
            }

            EntityPoolView<UnitData> units = _world.Entities.Units;
            long r2 = (long)Range * Range;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (StatusService.HasStatus(in unit, _shield)
                    && SpatialMath.DistanceSquared(metrics, Listener, unit.Transform.Position) < r2
                    && (Sight == null || Sight.Hears(unit.Owner, EntityId.None, unit.Transform.Position)))
                {
                    return 1;
                }
            }

            return 0;
        }
    }
}
