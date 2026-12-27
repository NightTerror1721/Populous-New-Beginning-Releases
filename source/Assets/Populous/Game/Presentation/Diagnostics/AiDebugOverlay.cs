using Populous.AI;
using Populous.AI.Claims;
using Populous.AI.Influence;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.Selection;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Movement;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Diagnostics
{
    /// <summary>
    /// What one computer tribe thinks, drawn over the bent terrain (plan F15.12, design module trace part Overlay,
    /// <c>ai.overlay</c>): an influence layer on the coarse cells near the camera's focus, its tasks (a line from each
    /// claimed unit to its task's target, coloured by kind) with its squads, or its plan (base, build and defence radii,
    /// defence posts and tower sites). Read-only, presentation-only; screen-space dots and lines on the selection overlay.
    /// No allocation per frame.
    /// </summary>
    public sealed class AiDebugOverlay
    {
        /// <summary>What is drawn.</summary>
        public enum Mode
        {
            Off = 0,
            Influence = 1,
            Tasks = 2,
            Plan = 3,
        }

        /// <summary><see cref="Layer"/> value that draws control (own − enemy) instead of one stored layer.</summary>
        public const int ControlLayer = -1;

        private const int RingDots = 48;

        private static readonly Color32 Held = new Color32(60, 220, 90, 0);
        private static readonly Color32 Lost = new Color32(230, 50, 50, 0);
        private static readonly Color32 Amount = new Color32(255, 200, 40, 0);
        private static readonly Color32 SquadColour = new Color32(255, 120, 230, 255);
        private static readonly Color32 RallyColour = new Color32(255, 255, 255, 255);
        private static readonly Color32 BaseColour = new Color32(80, 200, 255, 230);
        private static readonly Color32 DefenceColour = new Color32(255, 140, 40, 200);
        private static readonly Color32 PostColour = new Color32(255, 230, 60, 255);
        private static readonly Color32 TowerColour = new Color32(200, 120, 255, 255);
        private static readonly Color32 ForbidColour = new Color32(255, 60, 60, 230);
        private static readonly Color32 PreferColour = new Color32(80, 255, 120, 230);

        private readonly TerrainSampler _ground;
        private readonly TerrainScale _scale;
        private readonly MapMetrics _metrics;

        /// <summary>An overlay over <paramref name="ground"/>.</summary>
        public AiDebugOverlay(TerrainSampler ground, TerrainScale scale, MapMetrics metrics)
        {
            _ground = ground;
            _scale = scale;
            _metrics = metrics;
        }

        /// <summary>What is drawn now.</summary>
        public Mode Show { get; set; }

        /// <summary>The tribe drawn.</summary>
        public TribeId Tribe { get; set; }

        /// <summary>The influence layer drawn (<see cref="InfluenceLayer"/> value, or <see cref="ControlLayer"/>).</summary>
        public int Layer { get; set; } = ControlLayer;

        /// <summary>Half the side of the drawn square of coarse cells around the focus.</summary>
        public int RadiusCoarse { get; set; } = 14;

        /// <summary>Adds this frame's shapes to <paramref name="overlay"/>.</summary>
        public void AddTo(SelectionOverlay overlay, AiSystem ai, IWorldView world, in ScreenProjector projector, in CameraFrame frame)
        {
            if (Show == Mode.Off || overlay == null || ai == null || world == null)
            {
                return;
            }

            TribeAi tribe = ai.For(Tribe);
            if (tribe == null)
            {
                return;
            }

            switch (Show)
            {
                case Mode.Influence:
                    AddInfluence(overlay, tribe, projector, frame);
                    break;
                case Mode.Tasks:
                    AddTasks(overlay, tribe, world, projector, frame);
                    break;
                case Mode.Plan:
                    AddPlan(overlay, tribe, projector, frame);
                    break;
            }
        }

        private void AddInfluence(SelectionOverlay overlay, TribeAi tribe, in ScreenProjector projector, in CameraFrame frame)
        {
            InfluenceMap map = tribe.Influence;
            MapFacts facts = tribe.Shared.Map;
            if (facts == null || facts.Side != map.Side || Layer < ControlLayer || Layer >= InfluenceMap.LayerCount)
            {
                return;
            }

            int side = map.Side;
            WorldCoord focus = WorldCoord.FromUnits((int)(frame.FocusCells.x * MapMetrics.UnitsPerCell), (int)(frame.FocusCells.y * MapMetrics.UnitsPerCell));
            int centre = facts.CoarseIndex(_metrics.Wrap(focus));
            int cx = centre % side;
            int cz = centre / side;
            int peak = 1;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int dz = -RadiusCoarse; dz <= RadiusCoarse; dz++)
                {
                    for (int dx = -RadiusCoarse; dx <= RadiusCoarse; dx++)
                    {
                        int index = Wrap(cx + dx, side) + (Wrap(cz + dz, side) * side);
                        int value = ValueAt(map, index);
                        if (pass == 0)
                        {
                            int magnitude = value < 0 ? -value : value;
                            peak = magnitude > peak ? magnitude : peak;
                            continue;
                        }

                        if (value == 0 || !TryScreen(facts.CoarseCentre(index), projector, frame, out Vector2 screen))
                        {
                            continue;
                        }

                        Color32 colour = Layer != ControlLayer ? Amount : (value > 0 ? Held : Lost);
                        int magnitudeNow = value < 0 ? -value : value;
                        colour.a = (byte)(60 + (195L * magnitudeNow / peak));
                        overlay.AddDot(screen, 4f + (8f * magnitudeNow / peak), colour);
                    }
                }
            }
        }

        private int ValueAt(InfluenceMap map, int index) =>
            Layer == ControlLayer ? map.ControlAt(index) : map.At((InfluenceLayer)Layer, index);

        private void AddTasks(SelectionOverlay overlay, TribeAi tribe, IWorldView world, in ScreenProjector projector, in CameraFrame frame)
        {
            AiTaskStore tasks = tribe.Tasks;
            UnitClaims claims = tribe.Claims;
            IMoverPoolsView pools = world.Movers;
            for (int p = 0; p < pools.Count; p++)
            {
                IMoverPoolView pool = pools[p];
                for (int slot = 0; slot < pool.HighWater; slot++)
                {
                    if (!pool.IsAliveSlot(slot) || pool.Owner(slot) != tribe.Tribe)
                    {
                        continue;
                    }

                    ClaimOwner owner = claims.OwnerOf(pool.IdAt(slot));
                    if (owner.IsPost)
                    {
                        DrawPostUnit(overlay, tribe.Defence, owner.Post, pool.Transform(slot).Position, projector, frame);
                        continue;
                    }

                    if (owner.IsNone || owner.IsScript || !tasks.IsLive(owner.Task))
                    {
                        continue;
                    }

                    ref AiTask task = ref tasks.Get(owner.Task);
                    Color32 colour = KindColour(task.Kind);
                    bool hasFrom = TryScreen(pool.Transform(slot).Position, projector, frame, out Vector2 from);
                    if (hasFrom)
                    {
                        overlay.AddDot(from, 5f, colour);
                    }

                    if (TryTarget(task, out WorldCoord target) && TryScreen(target, projector, frame, out Vector2 to))
                    {
                        if (hasFrom)
                        {
                            colour.a = 120;
                            overlay.AddLine(from, to, 1.5f, colour);
                        }

                        overlay.AddDot(to, 7f, KindColour(task.Kind));
                    }
                }
            }

            SquadStore squads = tribe.Squads;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (!squads.IsUsed(slot))
                {
                    continue;
                }

                ref Squad squad = ref squads.At(slot);
                bool hasCentre = TryScreen(squad.Centre, projector, frame, out Vector2 centre);
                if (hasCentre)
                {
                    overlay.AddDot(centre, 12f, SquadColour);
                }

                if (TryScreen(squad.Rally, projector, frame, out Vector2 rally))
                {
                    overlay.AddDot(rally, 6f, RallyColour);
                }

                if (hasCentre && TryScreen(squad.Target, projector, frame, out Vector2 target))
                {
                    overlay.AddLine(centre, target, 3f, SquadColour);
                    overlay.AddDot(target, 10f, SquadColour);
                }
            }
        }

        private void AddPlan(SelectionOverlay overlay, TribeAi tribe, in ScreenProjector projector, in CameraFrame frame)
        {
            BaseLayout layout = tribe.Base;
            if (layout.HasCentre)
            {
                if (TryScreen(layout.Centre, projector, frame, out Vector2 centre))
                {
                    overlay.AddDot(centre, 14f, BaseColour);
                }

                AddRing(overlay, layout.Centre, layout.BuildRadius, BaseColour, projector, frame);
                AddRing(overlay, layout.Centre, layout.DefenceRadius, DefenceColour, projector, frame);
                if (layout.HasMainTower && TryScreen(_metrics.CellCenter(layout.MainTower), projector, frame, out Vector2 main))
                {
                    overlay.AddDot(main, 12f, TowerColour);
                }

                // The watch tower ground, the reincarnation site's hub and the build zones.
                if (layout.HasWatchTower && TryScreen(_metrics.CellCenter(layout.WatchTower), projector, frame, out Vector2 watch))
                {
                    overlay.AddDot(watch, 10f, TowerColour);
                }

                if (layout.HasSiteHub)
                {
                    AddRing(overlay, _metrics.CellCenter(layout.SiteHub), layout.SiteHubCells, BaseColour, projector, frame);
                }

                for (int z = 0; z < layout.ZoneCount; z++)
                {
                    ref readonly AiBuildZoneSpec zone = ref layout.ZoneAt(z);
                    AddRing(overlay, _metrics.CellCenter(zone.Cell), zone.RadiusCells, zone.Kind == AiBuildZoneKind.Forbid ? ForbidColour : PreferColour,
                        projector, frame);
                }
            }

            DefencePlan plan = tribe.Defence;
            for (int i = 0; i < plan.Count; i++)
            {
                ref DefencePost post = ref plan.At(i);
                bool hasAt = TryScreen(_metrics.CellCenter(post.Cell), projector, frame, out Vector2 at);
                if (hasAt)
                {
                    overlay.AddDot(at, 6f + post.Wanted, PostColour);
                }

                if (post.To != post.Cell && TryScreen(_metrics.CellCenter(post.To), projector, frame, out Vector2 to))
                {
                    overlay.AddDot(to, 6f, PostColour);
                    if (hasAt)
                    {
                        overlay.AddLine(at, to, 2f, PostColour);
                    }
                }
            }

            for (int i = 0; i < plan.TowerSiteCount; i++)
            {
                if (TryScreen(_metrics.CellCenter(plan.TowerSite(i)), projector, frame, out Vector2 site))
                {
                    overlay.AddDot(site, 9f, TowerColour);
                }
            }
        }

        private void AddRing(SelectionOverlay overlay, WorldCoord centre, int radiusCells, Color32 colour, in ScreenProjector projector, in CameraFrame frame)
        {
            if (radiusCells <= 0)
            {
                return;
            }

            float radiusUnits = radiusCells * MapMetrics.UnitsPerCell;
            for (int i = 0; i < RingDots; i++)
            {
                float angle = i * (2f * Mathf.PI / RingDots);
                WorldCoord point = WorldCoord.FromUnits(centre.UnitsX + (int)(Mathf.Cos(angle) * radiusUnits), centre.UnitsZ + (int)(Mathf.Sin(angle) * radiusUnits));
                if (TryScreen(point, projector, frame, out Vector2 screen))
                {
                    overlay.AddDot(screen, 3f, colour);
                }
            }
        }

        // A unit a defence post holds: a post-coloured dot and a faint line to its post.
        private void DrawPostUnit(SelectionOverlay overlay, DefencePlan plan, int postId, WorldCoord at, in ScreenProjector projector, in CameraFrame frame)
        {
            int index = plan.IndexOf(postId);
            if (index < 0 || !TryScreen(at, projector, frame, out Vector2 from))
            {
                return;
            }

            Color32 colour = PostColour;
            overlay.AddDot(from, 5f, colour);
            if (TryScreen(_metrics.CellCenter(plan.At(index).Cell), projector, frame, out Vector2 to))
            {
                colour.a = 120;
                overlay.AddLine(from, to, 1.5f, colour);
            }
        }

        private bool TryTarget(in AiTask task, out WorldCoord target)
        {
            if (task.TargetPoint != default)
            {
                target = task.TargetPoint;
                return true;
            }

            if (task.TargetCell != default)
            {
                target = _metrics.CellCenter(task.TargetCell);
                return true;
            }

            target = default;
            return false;
        }

        private bool TryScreen(WorldCoord at, in ScreenProjector projector, in CameraFrame frame, out Vector2 screen)
        {
            WorldCoord point = _metrics.Wrap(at);
            Vector2 cells = frame.NearestCopy(new Vector2(point.UnitsX, point.UnitsZ) / MapMetrics.UnitsPerCell);
            if (!frame.IsInView(cells))
            {
                screen = default;
                return false;
            }

            var drawn = new Vector3(cells.x, _scale.HeightToUnits(_ground.HeightAt(point)), cells.y);
            return projector.TryProject(frame.Bend(drawn), out screen, out _);
        }

        private static int Wrap(int value, int side)
        {
            int wrapped = value % side;
            return wrapped < 0 ? wrapped + side : wrapped;
        }

        private static Color32 KindColour(AiTaskKind kind)
        {
            unchecked
            {
                uint h = ((uint)kind + 1u) * 2654435761u;
                return new Color32((byte)(90 + ((h >> 8) & 165)), (byte)(90 + ((h >> 16) & 165)), (byte)(90 + ((h >> 24) & 165)), 230);
            }
        }
    }
}
