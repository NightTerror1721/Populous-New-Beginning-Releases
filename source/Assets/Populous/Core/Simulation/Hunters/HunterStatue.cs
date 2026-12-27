using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// A hunter a statue wakes (the statue, drives phases 4 and 2): 11: held 600 over the land in the statue's pose (phase 5)
    /// until the statue lifts it 64 (4) and it rises by a climb quartered each turn (3); freed (2) it climbs 18 turns (1); 12:
    /// it splits: 16 turns, copies 2 and 3 made, sliding 8 turns ± 0x200 off their heading, 16 turns, copies 4 and 5 made from
    /// them, sliding, 16 turns; at 8 left the copies wait their index × 16 turns (17) and hunt; at the end it turns 0x200 and
    /// hunts. Statue angels never age nor die.
    /// </summary>
    internal static class HunterStatue
    {
        /// <summary>One turn of a statue sub-state (others: nothing, like the original's copies at 14).</summary>
        internal static void Turn(World world, EntityId id, ref HunterState s, ref HunterTurn turn)
        {
            switch (s.Sub)
            {
                case HunterState.StatueRise:
                    Rise(world, id, ref s);
                    break;
                case HunterState.Split:
                    Split(world, id, ref s);
                    break;
                case HunterState.CopyStart:
                    CopyStart(world, ref s);
                    break;
            }
        }

        private static void Rise(World world, EntityId id, ref HunterState s)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            ref UnitData unit = ref world.Entities.Units.Get(id);
            if (s.SubEntry)
            {
                s.SubEntry = false;
                int ground = new TerrainSampler(world.Map).HeightAt(unit.Transform.Position);
                world.Entities.MoveUnit(id, unit.Transform.Position, ground + r.Cruise, unit.Transform.Heading, world.Tick);
                s.HeightGoal = ground + r.Cruise;
                s.Phase = 5;
                s.PhaseEntry = false;
                s.Mode = HunterState.ModeStill;
                s.SpeedGoal = 0;
                HunterBody.HoldStatue(ref s, r);
            }

            unit = ref world.Entities.Units.Get(id);
            switch (s.Phase)
            {
                case 1:
                    if (s.PhaseEntry)
                    {
                        s.PhaseEntry = false;
                        s.DriftTimer = 0;
                        s.Mode = HunterState.ModeDrift;
                        s.Timer = (short)r.StatueReleaseTurns;
                        s.Climb = r.StatueReleaseClimb;
                        s.Cruise = r.Cruise;
                    }

                    if (--s.Timer < 1)
                    {
                        s.Enter(HunterState.Split);
                    }

                    break;
                case 2:
                    s.EnterPhase(1);
                    break;
                case 3:
                    s.Climb = System.Math.Max(r.StatueMinClimb, s.Climb >> 2);
                    world.Entities.MoveUnit(id, unit.Transform.Position, unit.Transform.Altitude + s.Climb, unit.Transform.Heading, world.Tick);
                    break;
                case 4:
                    s.Phase = 3;
                    s.Climb = r.StatueClimb;
                    HunterBody.ReleaseStatue(ref s, r);
                    world.Entities.MoveUnit(id, unit.Transform.Position, unit.Transform.Altitude + r.StatueLift, unit.Transform.Heading, world.Tick);
                    break;
            }
        }

        private static void Split(World world, EntityId id, ref HunterState s)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            FlyingHunters hunters = world.Hunters;
            TribeId owner = world.Entities.Units.Get(id).Owner;
            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.DriftTimer = 0;
                s.Mode = HunterState.ModeDrift;
                s.StatueIndex = 1;
                s.Timer = (short)r.StatueReleaseWait;
                s.Climb = r.StatueReleaseClimb;
                s.Cruise = r.Cruise;
                s.EnterPhase(0); // GS_AOD_STATUE_SHAMAN_PROTECT is cleared here (no such game flag yet)
            }

            switch (s.Phase)
            {
                case 0:
                case 3:
                    if (s.PhaseEntry)
                    {
                        s.PhaseEntry = false;
                        s.Timer = (short)r.SplitWait;
                    }

                    if (--s.Timer < 1)
                    {
                        s.EnterPhase((byte)(s.Phase == 0 ? 1 : 4));
                    }

                    break;
                case 1:
                    if (s.PhaseEntry)
                    {
                        s.PhaseEntry = false;
                        s.Timer = (short)r.SplitTurns;
                        Copy(world, id, 2);
                        s = ref hunters.Of(id);
                        Copy(world, id, 3);
                        s = ref hunters.Of(id);
                    }

                    if (--s.Timer < 1)
                    {
                        s.EnterPhase(2);
                    }

                    break;
                case 2:
                case 5:
                    if (s.PhaseEntry)
                    {
                        s.PhaseEntry = false;
                        s.Timer = (short)r.SplitTurns;
                    }

                    int first = s.Phase == 2 ? 2 : 4;
                    for (int i = 0; i < 2; i++)
                    {
                        EntityId copy = hunters.FindCopy(owner, first + i);
                        if (!copy.IsNone)
                        {
                            ref UnitData c = ref world.Entities.Units.Get(copy);
                            int side = i == 0 ? -r.SplitSide : r.SplitSide;
                            ref HunterState cs = ref hunters.Of(copy);
                            world.Entities.MoveUnit(copy, PieceMotion.Step(world.Map.Metrics, c.Transform.Position,
                                Angle.FromSteps((cs.Body + side) & Angle.StepMask), r.SplitSlide), c.Transform.Altitude, c.Transform.Heading, world.Tick);
                        }
                    }

                    if (--s.Timer < 1)
                    {
                        s.EnterPhase((byte)(s.Phase == 2 ? 3 : 6));
                    }

                    break;
                case 4:
                    if (s.PhaseEntry)
                    {
                        s.PhaseEntry = false;
                        s.Timer = (short)r.SplitTurns;
                        EntityId two = hunters.FindCopy(owner, 2);
                        if (!two.IsNone)
                        {
                            Copy(world, two, 4);
                        }

                        EntityId three = hunters.FindCopy(owner, 3);
                        if (!three.IsNone)
                        {
                            Copy(world, three, 5);
                        }

                        s = ref hunters.Of(id);
                    }

                    if (--s.Timer < 1)
                    {
                        s.EnterPhase(5);
                    }

                    break;
                case 6:
                    if (s.PhaseEntry)
                    {
                        s.PhaseEntry = false;
                        s.Timer = (short)r.SplitWait;
                    }

                    s.Timer--;
                    if (s.Timer == r.SplitTurns)
                    {
                        for (int k = 2; k <= 5; k++)
                        {
                            EntityId copy = hunters.FindCopy(owner, k);
                            if (!copy.IsNone)
                            {
                                hunters.Of(copy).Enter(HunterState.CopyStart);
                            }
                        }
                    }
                    else if (s.Timer < 1)
                    {
                        HunterFlight.SetAlong(ref s, s.Body + 0x200);
                        s.Enter(HunterState.Choose);
                    }

                    break;
            }
        }

        // Sub-state 17: waits index × 16 turns, then a random heading and the hunt.
        private static void CopyStart(World world, ref HunterState s)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.Timer = (short)(s.StatueIndex * r.SplitCopyWait);
            }

            if (--s.Timer < 1)
            {
                HunterFlight.SetAlong(ref s, world.Rng.NextInt(Angle.StepsPerTurn));
                s.Enter(HunterState.Choose);
            }
        }

        // a copy of the hunter (and of its state) at its place, sub-state 13, statue index <paramref name="index"/>.
        private static void Copy(World world, EntityId of, int index)
        {
            ref UnitData source = ref world.Entities.Units.Get(of);
            if (!world.Entities.TryCreateUnit(source.Definition, source.Owner, source.Transform.Position, source.Transform.Heading,
                source.Transform.Altitude, world.Tick, out EntityId copy))
            {
                return;
            }

            HunterState state = world.Hunters.Of(of);
            if (!FlyingHunterActivity.Begin(world, copy, state.Death, false))
            {
                return;
            }

            ref HunterState s = ref world.Hunters.Of(copy);
            state.Unit = copy;
            state.Prey = EntityId.None;
            state.StatueIndex = (byte)index;
            state.Sub = HunterState.CopyInit;
            state.SubEntry = true;
            state.PhaseEntry = false;
            s = state;
            world.Tribes.Recount(world.Entities);
        }
    }
}
