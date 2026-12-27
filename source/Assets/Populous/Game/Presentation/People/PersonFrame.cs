using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;
using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>
    /// How one person is drawn this frame (plan F5.6, F18.1 P6): whether it shows, where its foot is, how faint, how deep in the
    /// sea and which sheet cell of its look, tribe, pose, direction and frame. Plain data in, plain data out (<see cref="PersonTables"/>,
    /// <see cref="PersonFrameSets"/>), so the same code runs in <see cref="PersonView"/> and in the Burst job over every person.
    /// </summary>
    public static class PersonFrame
    {
        /// <summary>
        /// Computes <paramref name="unit"/> (<paramref name="id"/>); false when it is not drawn (out of view, inside, a flying hunter,
        /// hidden from the viewer, a soul in its last turns or under the sea, or a cell without a sprite).
        /// </summary>
        public static bool Compute(in UnitData unit, ulong id, in PersonFrameSettings frame, in PersonFrameSets.Data sets,
            in PersonTables.Data tables, out PersonBatch.Instance instance, out int cell)
        {
            instance = default;
            cell = -1;
            ref readonly EntityTransform transformData = ref unit.Transform;
            CameraFrame camera = frame.Camera;

            // Out of the view disc first: most people are, and the cull needs only the position. The foot point is interpolated (only
            // while it moved in the last tick) within a snap distance of where it stands, on the map copy nearest the focus: standing
            // further than that out of the disc, it is out whatever the slide.
            Vector2 now = camera.NearestCopy(PersonViewContext.CellsOf(transformData.Position.RawX, transformData.Position.RawZ));
            if (!camera.IsNearView(now, EntityInterpolation.SnapDistanceCells))
            {
                return false;
            }

            float alpha = frame.Alpha;
            bool moving = IsDrawnMoving(in unit, sets.Carried.Contains(id), frame.Tick, frame.TicksPerUnit, ref alpha);
            Vector2 cells = moving
                ? EntityInterpolation.Cells(camera.NearestCopy(PersonViewContext.CellsOf(transformData.PreviousPosition.RawX,
                    transformData.PreviousPosition.RawZ)), now, true, alpha)
                : now;
            if (!camera.IsInView(cells))
            {
                return false;
            }

            if (unit.InBuilding && !sets.ShownBuildings.Contains(unit.Inside.Raw))
            {
                return false; // inside a building (plan F9.9, D13): hidden and not picked
            }

            if (Populous.Simulation.Behaviours.Activities.ArmageddonReadyActivity.IsMustered(in unit))
            {
                return false; // Armageddon's mustered people wait unseen at their site
            }

            if (sets.Hunters.Contains(id))
            {
                // A flying hunter's person is invisible; its body is drawn by HunterBodiesView.
                return false;
            }

            TribeId viewer = frame.Viewer;
            if (PersonVisibility.IsHidden(in unit, viewer))
            {
                return false; // another tribe's invisible person (PersonVisibility)
            }

            bool faint = PersonVisibility.IsFaint(in unit, viewer);
            int death = unit.Life == UnitLife.Dying && unit.DeathPlusOne > 0 && unit.DeathPlusOne <= tables.Deaths.Length ? unit.DeathPlusOne - 1 : -1;
            PersonTables.DeathRule rule = death >= 0 ? tables.Deaths[death] : default;
            if (death >= 0 && rule.Hidden)
            {
                return false; // the soul's last turns
            }

            float altitude = EntityInterpolation.Altitude(in transformData, moving, alpha);
            if (death >= 0 && rule.Rise > 0)
            {
                // The soul goes up its rise a turn, slid over the turn.
                altitude += rule.Rise * TurnsSince(frame.Tick, unit.PoseSinceTick, alpha, tables.TicksPerTurn);
            }

            if (death >= 0 && rule.Soul && altitude < 0f)
            {
                // A drowned body's soul goes up from where it sank: under the sea it is not seen; it shows from the surface
                // (Krampus's 1.5 comparison, 2026-11-28).
                return false;
            }

            float fade = death >= 0 ? rule.Fade / 255f : 0f;
            if (faint)
            {
                fade = Mathf.Max(fade, PersonView.FaintFade);
            }

            var foot = new Vector3(cells.x, altitude * frame.UnitsPerHeight, cells.y);

            // In the sea (drowning, or its body under the line): whole at the surface, then the sea hides what has sunk.
            bool inSea = unit.Activity.Kind == ActivityKinds.Drowning || (death >= 0 && altitude < 0f);
            float waterCut = inSea ? Mathf.Max(-foot.y, 0f) * Mathf.Max(camera.Up.y, 0f) : 0f;
            if (inSea && waterCut == 0f)
            {
                waterCut = 1e-6f; // at the surface: nothing cut yet, but still drawn as in the sea
            }

            // Sunk deeper, the eye's ray to its foot crosses the sea further in front (more so from a low camera): the pull grows with
            // the depth, so only the sea line above its foot hides it, as the 1.5's whole sprite under the sea drawn after it.
            float depthBias = inSea ? PersonView.InSeaDepthBias + (PersonView.SunkDepthBias * Mathf.Max(-foot.y, 0f)) : PersonView.OnLandDepthBias;

            cell = CellOf(in unit, id, frame.Tick, camera.YawSteps, alpha, viewer, in tables);
            if (cell < 0 || tables.Cells[cell].Group < 0)
            {
                return false;
            }

            PersonTables.Cell shown = tables.Cells[cell];
            instance = new PersonBatch.Instance
            {
                Foot = new Vector4(foot.x, foot.y, foot.z, fade),
                Quad = shown.Quad,
                UvRect = shown.UvRect,
                Extra = new Vector4(waterCut, depthBias, ColourTribe(in unit, frame.Tick, in tables), 0f),
            };
            return true;
        }

        /// <summary>
        /// True when <paramref name="unit"/> is drawn blended between its previous and current transform, <paramref name="alpha"/>
        /// then the blend: the runner's alpha while it moved in the last tick, or the slide over the whole turn for what is put in
        /// place once a turn (held by a flying hunter, <paramref name="carried"/> round a whirlwind, drowning, a body under the sea).
        /// </summary>
        public static bool IsDrawnMoving(in UnitData unit, bool carried, long tick, int ticksPerUnit, ref float alpha)
        {
            ref readonly EntityTransform transformData = ref unit.Transform;
            if (Populous.Simulation.Behaviours.Activities.HeldActivity.IsHeldBy(in unit, unit.Activity.Target) || carried
                || unit.Activity.Kind == ActivityKinds.Drowning || (unit.Life == UnitLife.Dying && transformData.Altitude < 0))
            {
                // A drowning body drifts and sinks once a turn on its own turn (in the original: 16 down, 40 out a turn): slid
                // over the whole turn, not in the one tick it moved on. In a flying hunter's hand or carried round a whirlwind:
                // put there once a turn (the hunter's or the carries' turn), slid over that turn as the hunter's body is.
                return EntityInterpolation.IsMovingThisTurn(in transformData, tick - 1, ticksPerUnit, alpha, out alpha);
            }

            // The tick counts completed ticks; a walker's turn step is slid over its turn (MoveSpan).
            return EntityInterpolation.IsMovingSpan(in transformData, tick - 1, alpha, out alpha);
        }

        /// <summary>
        /// Raw tribe whose colours a person is drawn in (the recolour row, plan F19.4.4): its owner, or the tribe a disguised
        /// spy imitates.
        /// </summary>
        public static byte ColourTribe(in UnitData unit, long tick, in PersonTables.Data tables)
        {
            if (unit.DisguisedAs.IsNeutral)
            {
                return unit.Owner.Raw;
            }

            // A disguised spy: the colours of the tribe it imitates, flickering with its own every 2 turns while the disguise
            // is not ready.
            return Populous.Simulation.Combat.Disguise.IsShowing(in unit) || ((tick / tables.TicksPerTurn) & 2) != 0
                ? unit.DisguisedAs.Raw : unit.Owner.Raw;
        }

        /// <summary>
        /// The sheet cell <paramref name="unit"/> shows now, wherever it is (no view cull): its clip (people.json poseClips,
        /// plan F8.7), the wood clip while carrying, then the pose's clip, its fallback, stand; knocked off its feet, carried
        /// or in a panic: the fly / roll / flee clip, read from the simulation's state. The row turns with the camera
        /// (<see cref="SpriteDirection"/>). The side panel's shaman portrait shows it too.
        /// </summary>
        public static int CellOf(in UnitData unit, ulong id, long tick, int cameraYawSteps, float alpha, TribeId viewer,
            in PersonTables.Data tables)
        {
            int definition = unit.Definition.Value;
            int look = definition < tables.LookOfDefinition.Length ? tables.LookOfDefinition[definition] : tables.PlaceholderLook;
            byte tribe = ColourTribe(in unit, tick, in tables);
            if (!unit.DisguisedAs.IsNeutral && viewer != unit.Owner && tables.DisguiseLook >= 0)
            {
                look = tables.DisguiseLook; // any other tribe sees a disguised spy as a brave
            }

            UnitPose pose = PersonPoses.Drawn(in unit, out long since);
            if (pose == UnitPose.Riding && !EntityInterpolation.IsMovingSpan(in unit.Transform, tick - 1, alpha, out _))
            {
                pose = UnitPose.RidingStill; // the vehicle stands: the paddle's first frame
            }

            int row = SpriteDirection.Row(cameraYawSteps, unit.Transform.Heading.Steps);
            int poseIndex = (int)pose;
            if ((uint)poseIndex >= (uint)tables.PoseRules.Length)
            {
                poseIndex = (int)UnitPose.Standing;
            }

            int clip = tables.ClipOf[PersonTables.ClipSlot(look, tribe, poseIndex, unit.CarriedWood > 0, tables.PoseRules.Length)];

            // A death naming a clip of its own plays it as it is, looping or not; held, its last frame. A look without it shows
            // the death's fallback, turning (the wild soul: WILD_FLY 108, 0x5b).
            int death = pose == UnitPose.Dying && unit.DeathPlusOne > 0 && unit.DeathPlusOne <= tables.Deaths.Length ? unit.DeathPlusOne - 1 : -1;
            if (death >= 0 && tables.Deaths[death].HasPose)
            {
                PersonTables.DeathRule rule = tables.Deaths[death];
                int at = (((look * PersonTables.Owners) + tribe) * tables.DeathCount) + death;
                int dying = tables.DeathClip[at];
                int fallback = tables.DeathFallbackClip[at];
                if (dying < 0 && fallback >= 0)
                {
                    PersonTables.Clip turning = tables.Clips[fallback];
                    int turned = unit.Transform.Heading.Steps + (int)(rule.FallbackSpin * TurnsSince(tick, since, alpha, tables.TicksPerTurn));
                    int turnedRow = SpriteDirection.Row(cameraYawSteps, turned & 2047);
                    return CellAt(in turning, turnedRow, DeathFrame(in rule, in turning, tick, since, alpha));
                }

                if (dying >= 0 && (dying != clip || rule.Hold))
                {
                    PersonTables.Clip own = tables.Clips[dying];
                    int frame0 = rule.Hold ? own.FramesPerDirection - 1 : DeathFrame(in rule, in own, tick, since, alpha);
                    return CellAt(in own, row, frame0);
                }
            }

            PersonTables.Clip shown = tables.Clips[clip];
            PersonTables.PoseRule poseRule = tables.PoseRules[poseIndex];
            int frame = poseRule.Still ? 0
                : poseRule.HoldTicks > 0 || poseRule.HoldRandomTurns > 0
                ? PersonAnimationClock.FrameWithHold(tick, since, shown.TicksPerFrame, shown.FramesPerDirection, tables.TicksPerTurn,
                    poseRule.HoldTicks, poseRule.HoldRandomTurns, id ^ (ulong)since)
                : PersonAnimationClock.Frame(tick, since, shown.TicksPerFrame, shown.FramesPerDirection, shown.Loops && !poseRule.Once);
            return CellAt(in shown, row, frame);
        }

        private static int CellAt(in PersonTables.Clip clip, int row, int frame) => clip.FirstCell + (row * clip.FramesPerDirection) + frame;

        // A death's clip frame: on the death's own clock when it has one (the soul thing's clips move on the 1.5's 30 Hz
        // animation clock), else at the clip's pace.
        internal static int DeathFrame(in PersonTables.DeathRule rule, in PersonTables.Clip clip, long tick, long since, float alpha)
        {
            if (rule.ClockTicksPerFrame <= 0f)
            {
                return PersonAnimationClock.Frame(tick, since, clip.TicksPerFrame, clip.FramesPerDirection, clip.Loops);
            }

            if (clip.FramesPerDirection <= 1)
            {
                return 0;
            }

            long frame = (long)(System.Math.Max(0f, tick - since + alpha) / rule.ClockTicksPerFrame);
            return clip.Loops ? (int)(frame % clip.FramesPerDirection) : (int)System.Math.Min(frame, clip.FramesPerDirection - 1);
        }

        // Turns since the pose's clip started, with the tick's slide (alpha) between ticks.
        private static float TurnsSince(long tick, long since, float alpha, int ticksPerTurn) =>
            System.Math.Max(0f, (tick - since + alpha) / ticksPerTurn);
    }
}
