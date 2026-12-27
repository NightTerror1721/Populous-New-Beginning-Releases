using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Hunters;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>flying-hunter</c> (the original person state 28 ANGEL_ROAM): the Angel of Death's life, from its first turn to its
    /// last. Every turn: its wings (sound 0xdb), its breath while it lasts (0xdc), a statue's or focused hunter's health back
    /// to 16000, below 3 health it explodes, one turn less to live, a whirlwind's knock spins it (sub-state 16), a push makes
    /// it wander (2), one hit forgotten every 8 turns. Then its sub-state (<see cref="HunterState"/>): it appears rising 100 →
    /// 600 by 8 with smoke (1, 36 turns); wanders (2, 40 turns); picks a target on the whole map (4: the nearest enemy hunter,
    /// else the nearest enemy person); travels there by the lowest route, hovering 24 turns at each route point and searching
    /// the 13 × 13 cells round it (5); approaches the victim, dives on it and carries it 28 turns, throwing it at 20 (6,
    /// <see cref="HunterAttack"/>); after 2,500 turns or 40 victims it fades 16 turns (7) and goes in a sphere of smoke (8), or
    /// explodes when beaten; rises out of a statue and splits into five (10 … 14, 17, <see cref="HunterStatue"/>). Then its
    /// flight (<see cref="HunterFlight"/>), its victim held at its hand. The camera fly-by (9) is not run: it follows the local
    /// player's camera (the original skips it in network games too). All numbers in <c>behaviour.hunter</c>; state in
    /// <see cref="FlyingHunters"/>.
    /// </summary>
    public sealed class FlyingHunterActivity : IUnitActivityHandler
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.FlyingHunter;

        /// <summary>
        /// Makes <paramref name="unit"/> a hunter now, its victims dying <paramref name="death"/> (−1: the default); with
        /// <paramref name="statue"/> it starts in a statue (sub-state 10). False when it cannot be harmed.
        /// </summary>
        public static bool Begin(World world, EntityId unit, int death, bool statue)
        {
            if (!world.Harm.IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            ActivityContext c = ActivityContext.For(world, unit, world.Tick, world.Events);
            ActivityMachine.Change(in c, ref data, ActivityKinds.FlyingHunter, OrderHandle.None, ActivityExit.Replaced);
            ref HunterState s = ref world.Hunters.Of(unit);
            s.Death = death;
            if (statue)
            {
                s.Enter(HunterState.StatueInit);
            }

            return true;
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            world.Hunters.Start(context.Id, -1);
            Cue(world, context.Id, world.Definitions.Content.HunterCues.Created, unit.Transform.Position); // Sound 0xd8
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            EntityId id = context.Id;
            if (!world.Hunters.IsHunter(id))
            {
                world.Hunters.Start(id, -1);
            }

            ref HunterState s = ref world.Hunters.Of(id);
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            HunterCues cues = world.Definitions.Content.HunterCues;
            s.Turn++;
            HunterBody.BeginTurn(ref s);
            Cue(world, id, cues.Wings, unit.Transform.Position);
            if (s.Sub == HunterState.Init || s.Sub == HunterState.StatueInit || s.Sub == HunterState.CopyInit)
            {
                s.Sub++;
                s.Speed = 0;
                s.DriftTimer = 0;
            }

            Upkeep(world, id, ref s, r);
            bool breathing = s.Breath > 0;
            if (breathing)
            {
                s.Breath--;
            }

            Interrupts(ref s, r);
            var turn = new HunterTurn { Check = true };
            switch (s.Sub)
            {
                case HunterState.Appear:
                    Appear(world, id, ref s, r, cues);
                    break;
                case HunterState.Wander:
                    Wander(world, ref s, r, ref turn);
                    break;
                case HunterState.Choose:
                    Choose(world, id, ref s, ref turn);
                    break;
                case HunterState.Travel:
                    Travel(world, id, ref s, r, ref turn);
                    break;
                case HunterState.Attack:
                    HunterAttack.Turn(world, id, ref s, ref turn);
                    break;
                case HunterState.Fade:
                    turn.Check = false;
                    Fade(world, id, ref s, r, cues);
                    break;
                case HunterState.End:
                    End(world, id, ref s, cues);
                    return ActivityResult.Continue;
                case HunterState.Spin:
                    Spin(world, ref s, r);
                    break;
                default:
                    HunterStatue.Turn(world, id, ref s, ref turn);
                    break;
            }

            s = ref world.Hunters.Of(id); // statue copies may have been made
            if (turn.Roaming && s.StatueIndex == 1)
            {
                s.Flags |= HunterFlags.Focused; // the statue's first angel (the camera follows it in the original)
            }

            if (turn.Check && s.StatueIndex == 0)
            {
                if (s.Lifetime == 0 || s.Kills >= r.KillCap)
                {
                    s.Enter(HunterState.Fade);
                }
                else if ((s.Flags & HunterFlags.ExplodePending) != 0)
                {
                    world.Faces.ExplodeBody(id, s.BodyPose);
                    s.BodyGone = true;
                    Cue(world, id, cues.Killed, world.Entities.Units.Get(id).Transform.Position);
                    s.Enter(HunterState.End);
                }
            }

            HunterFlight.Fly(world, id, ref s, s.Committed);
            HoldAndPuff(world, id, ref s, r, cues, in turn, breathing);
            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            context.World.Hunters.Remove(context.Id);
        }

        /// <summary>
        /// A cue anchored on the hunter at <paramref name="at"/> and <paramref name="altitude"/> (the hunter's own when not given):
        /// its height is counted from the hunter's altitude, as the view adds the unit's lift over the land at the cue point.
        /// </summary>
        internal static void Cue(World world, EntityId hunter, int cue, WorldCoord at, int altitude = int.MinValue, int param = 0)
        {
            if (world.Events == null || cue < 0)
            {
                return;
            }

            int own = world.Entities.Units.Get(hunter).Transform.Altitude;
            int height = altitude == int.MinValue ? 0 : altitude - own;
            world.Events.Emit(EffectEvents.CueEvent(world.Tick, hunter, cue, height, param, at));
        }

        // Health and lifetime: statue angels and the focused one are kept at 16000; below 3 it explodes.
        private static void Upkeep(World world, EntityId id, ref HunterState s, HunterRules r)
        {
            if (s.StatueIndex != 0)
            {
                world.Hunters.SetHealth(id, r.InvulnerableHealth);
            }
            else if (world.Entities.Units.Get(id).Health < r.ExplodeBelow)
            {
                s.Flags |= HunterFlags.ExplodePending;
            }

            if ((s.Flags & HunterFlags.Focused) != 0)
            {
                world.Hunters.SetHealth(id, r.InvulnerableHealth);
            }
            else if (s.Lifetime > 0)
            {
                s.Lifetime--;
            }
        }

        // A whirlwind's knock (→ 16) or a push (→ 2), unless it is busy; hits forgotten one every 8 turns.
        private static void Interrupts(ref HunterState s, HunterRules r)
        {
            byte sub = s.Sub;
            bool busy = sub == HunterState.Appear || sub == HunterState.StatueRise || sub == HunterState.Split || sub == HunterState.CopyIdle
                || sub == HunterState.Spin || sub == HunterState.Fade || sub == HunterState.End;
            if ((s.Flags & HunterFlags.WhirlwindAffected) != 0)
            {
                s.Flags &= ~HunterFlags.WhirlwindAffected;
                if (!busy && !(sub == HunterState.Attack && s.Phase != 0))
                {
                    s.Enter(HunterState.Spin);
                }
            }

            if ((s.Flags & HunterFlags.Thrown) == 0)
            {
                if (s.Hits > 0 && r.HitDecayEvery > 0 && s.Turn % r.HitDecayEvery == 0)
                {
                    s.Hits--;
                }
            }
            else if (!busy && sub != HunterState.Attack)
            {
                s.Enter(HunterState.Wander);
            }

            if (s.SubEntry || s.PhaseEntry)
            {
                s.Flags &= ~HunterFlags.Backwards;
            }
        }

        // Sub-state 1: 100 up at once (sound 0xb2), drifting up to 600 by 8 for 36 turns, two smoke puffs a turn within 640 of it.
        private static void Appear(World world, EntityId id, ref HunterState s, HunterRules r, HunterCues cues)
        {
            ref UnitData unit = ref world.Entities.Units.Get(id);
            WorldCoord at = unit.Transform.Position;
            var ground = new TerrainSampler(world.Map);
            if (s.SubEntry)
            {
                int altitude = Math.Max(unit.Transform.Altitude, ground.HeightAt(at)) + r.RiseLift;
                world.Entities.MoveUnit(id, at, altitude, unit.Transform.Heading, world.Tick);
                s.BodyScale = 0;
                Cue(world, id, cues.Appear, at);
            }

            for (int i = 0; i < r.RiseSmokePuffs; i++)
            {
                Angle angle = Angle.FromSteps(world.Rng.NextInt(Angle.StepsPerTurn));
                WorldCoord puff = Pieces.PieceMotion.Step(world.Map.Metrics, at, angle, world.Rng.NextInt(r.RiseSmokeReach));
                Cue(world, id, cues.RiseSmoke, puff, ground.HeightAt(puff) - r.RiseSmokeBelow);
            }

            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.DriftTimer = 0;
                s.Mode = HunterState.ModeDrift;
                s.Timer = (short)r.RiseTurns;
                s.Climb = r.RiseClimb;
                s.Cruise = r.Cruise;
            }

            if (--s.Timer < 1)
            {
                s.BodyScale = -1;
                s.Enter(HunterState.Choose); // 9 (the camera fly-by) outside network games: not run
            }
            else
            {
                // Growing: none for two turns, then (0x22 − t) / 0x18 of its size, its own size from t = 10.
                int grown = r.RiseScaleFrom - s.Timer;
                if (grown >= r.RiseScaleTurns)
                {
                    s.BodyScale = -1;
                }
                else if (grown > 0 && s.BodyScale >= 0)
                {
                    s.BodyScale = OwnSize(world, id) * grown / r.RiseScaleTurns;
                }
            }
        }

        // The body object's own size, or 256 for a unit with no body.
        private static int OwnSize(World world, EntityId id)
        {
            UnitBody body = world.Definitions.Source.Units[world.Entities.Units.Get(id).Definition.Value].Body;
            return body != null ? body.Scale : 256;
        }

        // Sub-state 2: drifts 40 turns; one turn in 64 a breath.
        private static void Wander(World world, ref HunterState s, HunterRules r, ref HunterTurn turn)
        {
            turn.Roaming = true;
            Breathe(world, ref s, r.BreathChance, r.BreathTurns);
            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.DriftTimer = 0;
                s.Mode = HunterState.ModeDrift;
                s.Timer = (short)r.WanderTurns;
                s.Climb = r.WanderClimb;
                s.Cruise = r.Cruise;
            }

            if (--s.Timer < 1)
            {
                s.Enter(HunterState.Choose);
            }
        }

        // Sub-state 4: a target on the whole map (→ 5), or nobody (→ 2).
        private static void Choose(World world, EntityId id, ref HunterState s, ref HunterTurn turn)
        {
            if ((s.Flags & HunterFlags.Focused) == 0)
            {
                turn.Roaming = true;
                s.Mode = HunterState.ModeDrift;
            }

            EntityId target = HunterSearch.WholeMap(world, id, in s);
            if (target.IsNone)
            {
                s.Enter(HunterState.Wander);
                return;
            }

            s.TargetPoint = world.Entities.Units.Get(target).Transform.Position;
            s.Enter(HunterState.Travel);
        }

        // Sub-state 5: phase 0 the route, phase 1 the hover and the search.
        private static void Travel(World world, EntityId id, ref HunterState s, HunterRules r, ref HunterTurn turn)
        {
            turn.Roaming = true;
            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.Cruise = r.Cruise;
                s.EnterPhase(0);
            }

            if (s.Phase == 0)
            {
                if (HunterRoute.Step(world, id, ref s))
                {
                    s.EnterPhase(1);
                }

                return;
            }

            if (!Hover(world, ref s, r))
            {
                return;
            }

            Breathe(world, ref s, r.BreathChance, r.BreathTurns);
            EntityId prey = HunterSearch.Round(world, id, in s);
            s.Prey = prey;
            if (!prey.IsNone)
            {
                s.Enter(HunterState.Attack);
            }
            else if (IdleMoves.WithinBox(world, world.Entities.Units.Get(id).Transform.Position, s.TargetPoint, r.NearTarget - 1))
            {
                s.Enter(HunterState.Wander);
            }
            else
            {
                s.Enter(HunterState.Travel);
            }
        }

        // hovers 24 turns along its heading at 4, 600 over the land, looking round ± 0x71. True when done.
        private static bool Hover(World world, ref HunterState s, HunterRules r)
        {
            if (s.PhaseEntry)
            {
                s.PhaseEntry = false;
                s.Mode = HunterState.ModeHover;
                s.SpeedGoal = r.HoverSpeed;
                s.Climb = r.HoverClimb;
                s.Timer = (short)r.HoverTurns;
                s.HeightGoal = s.Cruise + HunterFlight.Top(world, world.Entities.Units.Get(s.Unit).Transform.Position);
                HunterFlight.SetAlong(ref s, s.MoveHeading);
            }

            int look = (s.Turn & r.HoverLookBit) == 0 ? -r.HoverLook : r.HoverLook;
            s.Body = Angle.FromSteps(s.Body).RotateTowards(Angle.FromSteps((s.MoveHeading + look) & Angle.StepMask), r.TurnRate).Steps;
            return --s.Timer < 1;
        }

        // Sub-state 7: 16 turns at cruise 500, still (the model shrinks: the view).
        private static void Fade(World world, EntityId id, ref HunterState s, HunterRules r, HunterCues cues)
        {
            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.Speed = 0;
                s.SpeedGoal = 0;
                s.Mode = HunterState.ModeDrift;
                s.Cruise = r.FadeCruise;
                s.Climb = r.FadeClimb;
                s.Timer = (short)r.FadeTurns;
                s.BodyScale = 0;
                Cue(world, id, cues.Fade, world.Entities.Units.Get(id).Transform.Position);
            }

            if (s.BodyScale >= 0)
            {
                s.BodyScale = OwnSize(world, id) * s.Timer / r.FadeScaleDivisor; // shrinking: 16/16 … 1/16
            }

            if (--s.Timer == 0)
            {
                s.Enter(HunterState.End);
            }
        }

        // Sub-state 8: sound 0xb2; the sphere of smoke unless it exploded; gone.
        private static void End(World world, EntityId id, ref HunterState s, HunterCues cues)
        {
            WorldCoord at = world.Entities.Units.Get(id).Transform.Position;
            Cue(world, id, (s.Flags & HunterFlags.ExplodePending) != 0 ? cues.Gone : cues.Leave, at);
            world.Entities.RequestDestroy(id);
        }

        // Sub-state 16 (a whirlwind): thrown 0xa00 at a random heading, spinning ever slower for 16 turns, toward 0x600 high; → 2.
        private static void Spin(World world, ref HunterState s, HunterRules r)
        {
            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.Mode = HunterState.ModeSpin;
                s.HeightGoal = r.SpinHeight;
                s.Climb = r.SpinClimb;
                HunterFlight.Launch(ref s, r.SpinSpeed, world.Rng.NextInt(Angle.StepsPerTurn));
                s.Flags &= ~(HunterFlags.Backwards | HunterFlags.Thrown);
                s.Aux = (sbyte)Math.Min(sbyte.MaxValue, r.SpinTurns);
            }

            if (--s.Aux < 1)
            {
                s.Flags &= ~(HunterFlags.Ballistic | HunterFlags.Backwards);
                s.Vx = 0;
                s.Vz = 0;
                s.Enter(HunterState.Wander);
            }
        }

        /// <summary>One turn in <paramref name="chance"/> a breath of <paramref name="turns"/> turns.</summary>
        internal static void Breathe(World world, ref HunterState s, int chance, int turns)
        {
            if (chance > 0 && world.Rng.NextInt(chance) == 0)
            {
                s.Breath = (short)turns;
            }
        }

        // After the flight: the victim at the hand, the release's explosion there, the breath's puff 0x80 ahead of it.
        private static void HoldAndPuff(World world, EntityId id, ref HunterState s, HunterRules r, HunterCues cues, in HunterTurn turn, bool breathing)
        {
            if (!world.Entities.Units.IsAlive(id) || world.Entities.Units.IsDestroyRequested(id))
            {
                return;
            }

            if (!turn.Holding && !turn.Released && !breathing)
            {
                return;
            }

            // The body's point 6, then 0x2e lower: the puff 0x80 further along the body, the victim never below the land.
            HunterBody.HandPoint(world, id, in s, out WorldCoord hand, out int handAltitude);
            int altitude = handAltitude - r.HoldDrop;
            if (breathing)
            {
                WorldCoord puff = Pieces.PieceMotion.Step(world.Map.Metrics, hand, Angle.FromSteps(s.Body), r.BreathAhead);
                Cue(world, id, cues.Breath, puff, altitude, s.Body);
            }

            if (turn.Holding && world.Harm.IsHarmable(s.Prey) && HeldActivity.IsHeldBy(in world.Entities.Units.Get(s.Prey), id))
            {
                int held = Math.Max(new TerrainSampler(world.Map).HeightAt(hand), altitude);
                world.Entities.MoveUnit(s.Prey, hand, held, Angle.FromSteps(s.Body), world.Tick);
            }

            if (turn.Released)
            {
                Cue(world, id, cues.Release, hand, altitude);
            }
        }
    }
}
