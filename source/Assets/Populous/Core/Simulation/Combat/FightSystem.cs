using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Movement;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// <c>combat.fights</c>: runs every fight once a turn, in record order, and is the only writer of the fights and of their
    /// fighters' steps. Pre-fight: the walker goes to the waiter (gives up after <c>formGiveUpTurns</c> of walking), shoves it
    /// away without harm, walks up again, and the fight engages around the target at a random angle. Engaged: fighters that are
    /// gone, dying, converted, out of the fight activity, off their feet (but when thrown), inside or too far are dropped;
    /// below two fighters, or with one tribe left, the fight ends; with more than two the anchor is the lone fighter of a side;
    /// every <c>reangleEveryTurns</c> turns, one time in two, the ring turns. Each fighter: walks to its spot and steps onto
    /// it, strikes as soon as its opponent is ready (the move by its roll band), and its ready victim reels from a light blow
    /// (then is knocked back, sliding, not rolling) or blocks any other; off its spot it walks back.
    /// </summary>
    public sealed class FightSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "combat.fights";

        private readonly World _world;
        private readonly int _death;

        /// <summary>The fights system of <paramref name="world"/>.</summary>
        public FightSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _death = world.Definitions.Content.TryFindDeath("killed", out int killed) ? killed : -1;
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            if (context.Tick % ticksPerTurn != 0 || _world.Fights.ActiveCount == 0)
            {
                return;
            }

            long turn = context.Tick / ticksPerTurn;
            FightStore store = _world.Fights;
            for (int fight = 0; fight < store.Capacity; fight++)
            {
                if (store.IsActive(fight))
                {
                    Run(fight, turn, context.Tick, context.Events);
                }
            }
        }

        private CombatRules Rules => _world.Definitions.Source.Behaviour.Combat;

        private void Run(int fight, long turn, long tick, ISimEventWriter events)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            f.AgeTurns++;
            Collect(fight);
            if (f.Count < 2 || OneTribe(fight))
            {
                End(fight, tick, events);
                return;
            }

            if (f.Status == FightPhase.Forming)
            {
                Form(fight, turn, tick, events);
                return;
            }

            Engaged(fight, turn, tick);
            store.Compact(fight); // fighters killed during this turn's blows
            if (store.Get(fight).Count < 2 || OneTribe(fight))
            {
                End(fight, tick, events);
            }
        }

        // Drops those that cannot hold their place any more.
        private void Collect(int fight)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            EntityPool<UnitData> units = _world.Entities.Units;
            long drop = (long)Rules.DropDistanceUnits << WorldCoord.SubUnitBits;
            for (int i = 0; i < f.Count; i++)
            {
                ref FighterSlot slot = ref store.Slot(fight, i);
                EntityId id = slot.Unit;
                if (id.IsNone)
                {
                    continue;
                }

                bool keep = _world.Harm.IsHarmable(id);
                if (keep)
                {
                    ref UnitData u = ref units.Get(id);
                    keep = u.Life == Populous.Simulation.Units.UnitLife.Alive && u.Activity.Kind == ActivityKinds.Fight && (u.Owner == f.SideA || u.Owner == f.SideB) && u.Inside.IsNone
                        && (!u.Movement.IsOffFeet || slot.Step == FighterStep.KnockedBack || slot.Step == FighterStep.Thrown);
                    if (keep && f.Status == FightPhase.Engaged)
                    {
                        WorldOffset d = _world.Map.Metrics.Offset(f.Centre, u.Transform.Position);
                        keep = d.LengthSquaredRaw() <= drop * drop;
                    }
                }

                if (!keep)
                {
                    if (store.FightOf(id) == fight)
                    {
                        store.Leave(id);
                    }
                    else
                    {
                        slot.Unit = EntityId.None;
                    }
                }
            }

            store.Compact(fight);
        }

        // A fight whose fighters are all of one tribe is over, however many are left.
        private bool OneTribe(int fight)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            TribeId first = TribeId.Neutral;
            bool any = false;
            for (int i = 0; i < f.Count; i++)
            {
                EntityId id = store.Slot(fight, i).Unit;
                if (id.IsNone)
                {
                    continue;
                }

                TribeId owner = _world.Entities.Units.Get(id).Owner;
                if (!any)
                {
                    first = owner;
                    any = true;
                }
                else if (owner != first)
                {
                    return false;
                }
            }

            return true;
        }

        // The pre-fight: slot 0 the target, slot 1 the attacker. The walker (sub 5) walks up to the waiter (sub 4, facing it);
        // within formUnits on both axes it shoves it away (sub 6: its light strike, no damage), the waiter is thrown back (sub
        // 7: 100 + rand 100 at half a turn ± 60°) and waits again, the walker walks up again (sub 8) and the fight forms when
        // it gets there. A walker that walks formGiveUpTurns without getting there gives up. Both walking (a meeting): the
        // fight forms as soon as they meet.
        private void Form(int fight, long turn, long tick, ISimEventWriter events)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            CombatRules rules = Rules;
            ref FighterSlot waiter = ref store.Slot(fight, 0);
            ref FighterSlot walker = ref store.Slot(fight, 1);
            EntityId first = waiter.Unit;
            EntityId second = walker.Unit;
            WorldCoord a = _world.Entities.Units.Get(first).Transform.Position;
            WorldCoord b = _world.Entities.Units.Get(second).Transform.Position;
            bool near = IdleMoves.WithinBox(_world, a, b, rules.FormUnits);
            bool walking = walker.Step == FighterStep.Approach || walker.Step == FighterStep.Rewalk;
            if (walking && --f.FormTimer <= 0)
            {
                End(fight, tick, events);
                return;
            }

            if (near && walking && (waiter.Step == FighterStep.Approach || (waiter.Step == FighterStep.Wait && (walker.Step == FighterStep.Rewalk || !rules.Shove))))
            {
                // The fight at the target, a random angle, both fighters to their spots.
                f.Status = FightPhase.Engaged;
                f.Centre = a;
                f.Angle = FightRandom.Below(ref f.Rng, 360);
                for (int i = 0; i < f.Count; i++)
                {
                    ref FighterSlot slot = ref store.Slot(fight, i);
                    slot.Step = FighterStep.Approach;
                    slot.Timer = 0;
                    ref UnitData fu = ref _world.Entities.Units.Get(slot.Unit);
                    if (fu.Pose >= UnitPose.FidgetA && fu.Pose <= UnitPose.FidgetC)
                    {
                        UnitPoses.Set(ref fu, UnitPose.Standing, tick); // a fidget cut short
                    }
                }

                FightPlace.Relocate(_world, fight, true);
                for (int i = 0; i < f.Count; i++)
                {
                    _world.FightStarter.VanishesOnEngaging(store.Slot(fight, i).Unit); // both to state 25: a ghost vanishes
                }

                Alert(f.SideA, in f, tick, events);
                Alert(f.SideB, in f, tick, events);
                return;
            }

            if (near && walker.Step == FighterStep.Approach && waiter.Step == FighterStep.Wait)
            {
                ref UnitData w = ref _world.Entities.Units.Get(second);
                MovementOrders.Stop(_world, second, tick);
                walker.Step = FighterStep.Shove;
                walker.Timer = (short)Math.Max(1, _world.Definitions.Unit(w.Definition).Combat.StrikeTurnsLight);
                UnitPoses.Set(ref w, UnitPose.StrikeLight, tick);
                Face(second, a);
                return;
            }

            switch (walker.Step)
            {
                case FighterStep.Shove:
                    if (--walker.Timer <= 2 && waiter.Step == FighterStep.Wait)
                    {
                        Throw(fight, b, tick);
                    }

                    if (walker.Timer <= 0)
                    {
                        _world.Events?.Emit(CombatEvents.Strike(tick, second, first, FighterStep.Shove));
                        Units.PersonSoundCues.Emit(_world, _world.Definitions.Content.PersonSounds.Push, second); // Push 0xd
                        walker.Step = FighterStep.Rewalk;
                        f.FormTimer = (short)Math.Min(short.MaxValue, rules.FormGiveUpTurns);
                        UnitPoses.Set(ref _world.Entities.Units.Get(second), UnitPose.Standing, tick);
                    }

                    break;
                default:
                    FormStep(fight, ref walker, second, a, turn, tick, rules);
                    break;
            }

            switch (waiter.Step)
            {
                case FighterStep.Thrown:
                    ref UnitData t = ref _world.Entities.Units.Get(first);
                    if (waiter.Timer > 0)
                    {
                        if (--waiter.Timer == 0)
                        {
                            UnitPoses.Set(ref t, UnitPose.Standing, tick);
                        }
                    }
                    else if (!t.Movement.IsOffFeet)
                    {
                        waiter.Step = FighterStep.Wait;
                    }

                    break;
                default:
                    FormStep(fight, ref waiter, first, b, turn, tick, rules);
                    break;
            }
        }

        // Sub 7 of the pre-fight: the waiter thrown back from the walker, no damage; it keeps its knocked clip, it does not roll.
        private void Throw(int fight, WorldCoord from, long tick)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            ref FighterSlot s = ref store.Slot(fight, 0);
            CombatRules rules = Rules;
            ref UnitData u = ref _world.Entities.Units.Get(s.Unit);
            MovementOrders.Stop(_world, s.Unit, tick);
            WorldOffset d = _world.Map.Metrics.Offset(u.Transform.Position, from);
            Angle toWalker = d.RawX != 0 || d.RawZ != 0 ? Angle.Atan2(d) : u.Transform.Heading;
            Face(s.Unit, from);
            int spread = FightRandom.Below(ref f.Rng, Math.Max(1, rules.ShoveSpread));
            Angle away = toWalker + Angle.FromSteps(Angle.HalfTurn - (rules.ShoveSpread / 2) + spread);
            int speed = rules.ShoveMin + FightRandom.Below(ref f.Rng, Math.Max(1, rules.ShoveRange));
            Push(s.Unit, away, speed);
            s.Step = FighterStep.Thrown;
            s.Timer = (short)Math.Max(0, rules.KnockbackTurns);
            u = ref _world.Entities.Units.Get(s.Unit);
            UnitPoses.Set(ref u, UnitPose.Pushed, tick);
            _world.Events?.Emit(CombatEvents.Knockback(tick, s.Unit, speed));
        }

        // a push along the ground, faster downhill and slower uphill (the drop over 32 u, 1 … 16, × speed / 16; at least 3).
        private void Push(EntityId unit, Angle heading, int speed)
        {
            ref UnitData u = ref _world.Entities.Units.Get(unit);
            var ground = new TerrainSampler(_world.Map);
            WorldCoord here = u.Transform.Position;
            WorldCoord ahead = _world.Map.Metrics.Wrap(here + WorldOffset.FromHeading(heading, Fixed32.FromInt(32)));
            int drop = ground.HeightAt(here) - ground.HeightAt(ahead);
            int step = Math.Min(16, Math.Max(1, Math.Abs(drop)));
            speed += (drop < 0 ? -1 : 1) * (step * speed / 16);
            speed = Math.Max(3, speed);
            int vx = (int)(((long)speed * heading.Sin().Raw) >> Fixed32.FractionBits);
            int vz = (int)(((long)speed * heading.Cos().Raw) >> Fixed32.FractionBits);
            MoverPush.Apply(_world, unit, vx, 0, vz);
        }

        private void FormStep(int fight, ref FighterSlot slot, EntityId unit, WorldCoord other, long turn, long tick, CombatRules rules)
        {
            if (slot.Step == FighterStep.Wait)
            {
                // Sub 4: on entry it stops and turns to the walker (once); then it stands, fidgeting 1 in 8. Timer: 0 = entry,
                // 1 = standing, more = the fidget's turns left + 1.
                if (slot.Timer == 0)
                {
                    MovementOrders.Stop(_world, unit, tick);
                    Face(unit, other);
                    slot.Timer = 1;
                }
                else if (slot.Timer > 1)
                {
                    if (--slot.Timer == 1)
                    {
                        UnitPoses.Set(ref _world.Entities.Units.Get(unit), UnitPose.Standing, tick);
                    }
                }
                else
                {
                    ref Fight f = ref _world.Fights.Get(fight);
                    if (FightRandom.Below(ref f.Rng, rules.WaitFidgetChance) == 0)
                    {
                        int turns = Fidget.Start(_world, unit, FightRandom.Below(ref f.Rng, Fidget.Rows), tick);
                        slot.Timer = (short)(turns > 0 ? turns + 1 : 1);
                    }
                }

                return;
            }

            if (!_world.Movers.TryGet(unit, out IMoverPool pool, out int mover))
            {
                return;
            }

            // Sub 5/8: a straight walk at the other fighter, no route: a waiter thrown onto ground the walk grid leaves out (a
            // shore) is still reached. Blocked, the walk slides, then falls back to a route.
            ref MoverState m = ref pool.Mover(mover);
            if (m.Status == MoveStatus.Idle || m.Status == MoveStatus.Failed || (m.RequestedGoal != other && turn % rules.FormRepathTurns == 0))
            {
                WalkStraight(unit, other, tick);
            }
        }

        // A fighter's straight walk crosses the cells of the building its goal, else its start, is in (in the original: a
        // person chasing its target may step on the cells of the building the target stands in, no other): the walker reaches a
        // wrecker inside the building, and the wrecker walks out to its spot by the door (defenders stood at a corner of the
        // building for ever). -1: no building, walls block.
        private int WallsFor(EntityId unit, WorldCoord goal) =>
            MovementOrders.TryBuildingBodyAt(_world, goal, out int slot)
            || MovementOrders.TryBuildingBodyAt(_world, _world.Entities.Units.Get(unit).Transform.Position, out slot)
                ? slot
                : -1;

        private void WalkStraight(EntityId unit, WorldCoord goal, long tick)
        {
            int walls = WallsFor(unit, goal);
            MovementOrders.BeginStraight(_world, unit, goal, tick, throughWalls: walls >= 0, walls);
        }

        private void Alert(TribeId tribe, in Fight f, long tick, ISimEventWriter events)
        {
            if (!tribe.IsNeutral && _world.CombatStats.FirstAlert(tribe))
            {
                events.Emit(CombatEvents.Alert(tick, tribe, f.Serial, f.Centre));
            }
        }

        private void Engaged(int fight, long turn, long tick)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            CombatRules rules = Rules;
            if (f.Count > 2)
            {
                Anchor(fight);
            }

            if (turn % rules.ReangleEveryTurns == 0 && (FightRandom.Next(ref f.Rng) & 1) != 0)
            {
                int delta = rules.ReangleMin + FightRandom.Below(ref f.Rng, rules.ReangleRange);
                f.Angle = (f.Angle + ((FightRandom.Next(ref f.Rng) & 1) != 0 ? delta : -delta)) & Angle.StepMask;
            }

            FightPlace.Relocate(_world, fight, turn % rules.ReangleEveryTurns == 0);

            int count = f.Count;
            for (int i = 0; i < count; i++)
            {
                if (!store.Slot(fight, i).Unit.IsNone)
                {
                    Step(fight, i, count, turn, tick, rules);
                }
            }
        }

        // With more than two fighters, the lone fighter of side A (else of side B) is the anchor (slot 0); the fight moves onto
        // it and turns half a turn.
        private void Anchor(int fight)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            int loneA = -1;
            int loneB = -1;
            int countA = 0;
            int countB = 0;
            for (int i = 0; i < f.Count; i++)
            {
                TribeId owner = _world.Entities.Units.Get(store.Slot(fight, i).Unit).Owner;
                if (owner == f.SideA)
                {
                    countA++;
                    loneA = i;
                }
                else
                {
                    countB++;
                    loneB = i;
                }
            }

            int lone = countA == 1 ? loneA : countB == 1 ? loneB : -1;
            if (lone <= 0)
            {
                return;
            }

            store.Swap(fight, 0, lone);
            f.Centre = _world.Entities.Units.Get(store.Slot(fight, 0).Unit).Transform.Position;
            f.Angle = (f.Angle + Angle.HalfTurn) & Angle.StepMask;
            for (int i = 0; i < f.Count; i++)
            {
                store.Slot(fight, i).Opponent = 0;
            }
        }

        private void Step(int fight, int i, int count, long turn, long tick, CombatRules rules)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            ref FighterSlot s = ref store.Slot(fight, i);
            EntityId id = s.Unit;
            ref UnitData u = ref _world.Entities.Units.Get(id);
            WorldCoord spot = FightSlots.Point(_world.Map.Metrics, f.Centre, f.Angle, i, count, rules.RingRadius);
            switch (s.Step)
            {
                case FighterStep.Approach:
                case FighterStep.Wait:
                    if (IdleMoves.WithinBox(_world, u.Transform.Position, spot, rules.SnapUnits) || Arrived(id, spot))
                    {
                        MovementOrders.Stop(_world, id, tick);
                        _world.Entities.MoveUnit(id, spot, new TerrainSampler(_world.Map).HeightAt(spot), u.Transform.Heading, tick); // onto it
                        if (i != 0)
                        {
                            Face(id, f.Centre); // sub 1 entry: all but slot 0 turn to the fight's centre, once
                        }

                        u = ref _world.Entities.Units.Get(id);
                        s.Step = FighterStep.Ready;
                        UnitPoses.Set(ref u, UnitPose.Standing, tick);
                    }
                    else
                    {
                        WalkTo(id, spot, tick);
                    }

                    return;
                case FighterStep.Ready:
                    if (!IdleMoves.WithinBox(_world, u.Transform.Position, spot, rules.SnapUnits) && !Arrived(id, spot))
                    {
                        s.Step = FighterStep.Approach; // off its spot (the ring turned, the anchor changed): back to it (sub 0)
                        WalkTo(id, spot, tick);
                        return;
                    }

                    Ready(fight, i, count, tick, rules);
                    return;
                case FighterStep.StrikeLight:
                case FighterStep.StrikeHeavy:
                case FighterStep.StrikeSpecial:
                case FighterStep.Block:
                    if (--s.Timer <= 0)
                    {
                        BlowSound(fight, in s, u.Definition);
                        s.Step = FighterStep.Approach;
                        UnitPoses.Set(ref u, UnitPose.Standing, tick);
                    }

                    return;
                case FighterStep.Stagger:
                    if (--s.Timer <= 0)
                    {
                        Knockback(fight, i, tick, rules);
                    }

                    return;
                case FighterStep.KnockedBack:
                    if (s.Timer > 0)
                    {
                        if (--s.Timer == 0)
                        {
                            UnitPoses.Set(ref u, UnitPose.Walking, tick);
                        }
                    }
                    else if (!u.Movement.IsOffFeet)
                    {
                        s.Step = FighterStep.Approach;
                        UnitPoses.Set(ref u, UnitPose.Standing, tick);
                        f.Centre = _world.Map.Metrics.CellCenter(_world.Map.Metrics.CellOf(f.Centre)); // re-centred on its cell
                    }

                    return;
            }
        }

        // Stopped at its spot after an exact walk (the walk ends within the arrival's own tolerance, which can exceed the snap).
        private bool Arrived(EntityId id, WorldCoord spot) =>
            _world.Movers.TryGet(id, out IMoverPool pool, out int mover) && pool.Mover(mover).Status == MoveStatus.Idle
            && pool.Mover(mover).RequestedGoal == spot && IdleMoves.WithinBox(_world, pool.Transform(mover).Position, spot, Rules.RingRadius / 4);

        private void WalkTo(EntityId id, WorldCoord spot, long tick)
        {
            if (!_world.Movers.TryGet(id, out IMoverPool pool, out int mover))
            {
                return;
            }

            ref MoverState m = ref pool.Mover(mover);
            if (m.RequestedGoal != spot || m.Status == MoveStatus.Idle || m.Status == MoveStatus.Failed)
            {
                WalkStraight(id, spot, tick);
            }
        }

        // Sub 1: strike (the original: no chance roll; strikeChance16 < 16 adds one) (slot 0 at a random other fighter, the
        // others at slot 0).
        private void Ready(int fight, int i, int count, long tick, CombatRules rules)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            ref FighterSlot s = ref store.Slot(fight, i);

            // No turn while ready: it turned on entry, and turns again only to strike or when struck. The original rolls no
            // chance here: a ready fighter on its spot strikes whenever its opponent is ready (16 = always).
            if (rules.StrikeChance16 < 16 && FightRandom.Below(ref f.Rng, 16) >= rules.StrikeChance16)
            {
                return;
            }

            int o = i == 0 ? 1 + FightRandom.Below(ref f.Rng, count - 1) : 0;
            ref FighterSlot opponent = ref store.Slot(fight, o);
            if (o == i || opponent.Unit.IsNone)
            {
                return;
            }

            s.Opponent = (byte)o;
            UnitCombat combat = _world.Definitions.Unit(_world.Entities.Units.Get(s.Unit).Definition).Combat;
            int r = FightRandom.Below(ref f.Rng, 16);
            FighterStep move;
            if (opponent.Step == FighterStep.Ready)
            {
                move = MoveFor(r, combat);
            }
            else if (r < 4 && count >= 3 && Near(fight, o, count, rules))
            {
                move = (r & 1) == 0 ? FighterStep.StrikeSpecial : FighterStep.StrikeHeavy; // the same roll's low bit
            }
            else
            {
                return;
            }

            Strike(fight, i, o, move, tick, rules);
        }

        /// <summary>
        /// The move a ready fighter makes against a ready opponent for the roll <paramref name="roll"/> (0 … 15): at or below
        /// <see cref="UnitCombat.MoveBandLow"/> the light move, above <see cref="UnitCombat.MoveBandHigh"/> the special move, else
        /// the heavy move (brave … firewarrior 4 / 13: 2 if ≤ 4, 3 for 5 … 13, 4 for 14 …; the shaman 6 / 6: 2 if ≤ 6, else 4).
        /// </summary>
        public static FighterStep MoveFor(int roll, UnitCombat combat) =>
            roll <= combat.MoveBandLow ? FighterStep.StrikeLight : roll > combat.MoveBandHigh ? FighterStep.StrikeSpecial : FighterStep.StrikeHeavy;

        // the busy opponent is still near its own spot (distance² < 0x1fa40, 360 u).
        private bool Near(int fight, int o, int count, CombatRules rules)
        {
            MapMetrics metrics = _world.Map.Metrics;
            ref Fight f = ref _world.Fights.Get(fight);
            WorldCoord at = _world.Entities.Units.Get(_world.Fights.Slot(fight, o).Unit).Transform.Position;
            WorldOffset d = metrics.Offset(at, FightSlots.Point(metrics, f.Centre, f.Angle, o, count, rules.RingRadius));
            long limit = (long)rules.BusyStrikeUnits << WorldCoord.SubUnitBits;
            return d.LengthSquaredRaw() < limit * limit;
        }

        // Sub 2 / 3 / 4 on entry: the blow, the opponent blocks (shaman) or reels (a light blow) if it was ready. Heavy → a
        // non-warrior's punch at the striker; a warrior's on a living victim: sword at the striker on a warrior, else flesh hit
        // at the striker + ouch on it.
        private void BlowSound(int fight, in FighterSlot s, DefinitionIndex striker)
        {
            if (_world.Events == null || s.Step == FighterStep.Block)
            {
                return;
            }

            Units.PersonSoundCues cues = _world.Definitions.Content.PersonSounds;
            if (s.Step != FighterStep.StrikeHeavy)
            {
                Units.PersonSoundCues.Emit(_world, cues.Push, s.Unit);
                return;
            }

            if (_world.Definitions.Unit(striker).Role != UnitRole.Warrior)
            {
                Units.PersonSoundCues.Emit(_world, cues.Punch, s.Unit);
                return;
            }

            EntityId victim = _world.Fights.Slot(fight, s.Opponent).Unit;
            if (!_world.Entities.Units.IsAlive(victim) || _world.Entities.Units.Get(victim).Life != Units.UnitLife.Alive)
            {
                return;
            }

            if (_world.Definitions.Unit(_world.Entities.Units.Get(victim).Definition).Role == UnitRole.Warrior)
            {
                Units.PersonSoundCues.Emit(_world, cues.Sword, s.Unit);
                return;
            }

            Units.PersonSoundCues.Emit(_world, cues.FleshHit, s.Unit);
            Units.PersonSoundCues.Emit(_world, cues.Ouch, victim);
        }

        private void Strike(int fight, int i, int o, FighterStep move, long tick, CombatRules rules)
        {
            FightStore store = _world.Fights;
            ref FighterSlot s = ref store.Slot(fight, i);
            ref FighterSlot v = ref store.Slot(fight, o);
            EntityId striker = s.Unit;
            EntityId victim = v.Unit;
            ref UnitData su = ref _world.Entities.Units.Get(striker);
            ref UnitData vu = ref _world.Entities.Units.Get(victim);
            UnitCombat sc = _world.Definitions.Unit(su.Definition).Combat;
            s.Step = move;
            s.Timer = (short)Math.Max(1, move == FighterStep.StrikeLight ? sc.StrikeTurnsLight : move == FighterStep.StrikeHeavy ? sc.StrikeTurnsHeavy : sc.StrikeTurnsSpecial);
            UnitPoses.Set(ref su, move == FighterStep.StrikeLight ? UnitPose.StrikeLight : move == FighterStep.StrikeHeavy ? UnitPose.StrikeHeavy : UnitPose.StrikeSpecial, tick);
            WorldCoord sp = su.Transform.Position;
            WorldCoord vp = vu.Transform.Position;

            // A ready victim reels from a light blow (sub 5, then knocked back) and blocks any other (sub 6); the shaman always
            // blocks. Only a ready victim turns to the striker (which the knockback reads, is set in that branch alone).
            if (v.Step == FighterStep.Ready)
            {
                WorldOffset toStriker = _world.Map.Metrics.Offset(vp, sp);
                if (toStriker.RawX != 0 || toStriker.RawZ != 0)
                {
                    v.HitFrom = (ushort)Angle.Atan2(toStriker).Steps;
                }

                Face(victim, sp);
                if (move == FighterStep.StrikeLight && rules.Shove && _world.Definitions.Unit(vu.Definition).Role != UnitRole.Shaman)
                {
                    v.Step = FighterStep.Stagger;
                    v.Timer = (short)Math.Max(1, rules.StaggerTurns);
                }
                else
                {
                    v.Step = FighterStep.Block;
                    v.Timer = (short)Math.Max(1, _world.Definitions.Unit(vu.Definition).Combat.BlockTurns);
                }

                UnitPoses.Set(ref vu, UnitPose.Blocking, tick);
            }

            Face(striker, vp);
            _world.Events?.Emit(CombatEvents.Strike(tick, striker, victim, move));
            MeleeHit.Strike(_world, striker, victim, move == FighterStep.StrikeSpecial, rules, _death);
        }

        // Sub 5 → 7: knocked back 35 + rand 70 straight behind it, held in the fight until it lands.
        private void Knockback(int fight, int i, long tick, CombatRules rules)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            ref FighterSlot s = ref store.Slot(fight, i);
            s.Step = FighterStep.KnockedBack;
            s.Timer = (short)Math.Max(0, rules.KnockbackTurns);
            ref UnitData u = ref _world.Entities.Units.Get(s.Unit);
            int speed = rules.KnockbackMin + FightRandom.Below(ref f.Rng, rules.KnockbackRange);
            Angle back = Angle.FromSteps(s.HitFrom) + Angle.HalfTurn; // away from whoever struck it
            Push(s.Unit, back, speed);
            u = ref _world.Entities.Units.Get(s.Unit);
            UnitPoses.Set(ref u, UnitPose.Blocking, tick); // it slides in its block clip, it does not roll
            _world.Events?.Emit(CombatEvents.Knockback(tick, s.Unit, speed));
        }

        // Every fight turn is instant.
        private void Face(EntityId unit, WorldCoord point)
        {
            if (!_world.Entities.Units.IsAlive(unit))
            {
                return;
            }

            WorldOffset d = _world.Map.Metrics.Offset(_world.Entities.Units.Get(unit).Transform.Position, point);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                MovementOrders.TurnNow(_world, unit, Angle.Atan2(d), _world.Tick);
            }
        }

        // Fight over: the fighters are released (their fight activity ends on their next turn), the standing tribe credited.
        private void End(int fight, long tick, ISimEventWriter events)
        {
            FightStore store = _world.Fights;
            ref Fight f = ref store.Get(fight);
            int left = 0;
            TribeId standing = TribeId.Neutral;
            bool oneSide = true;
            for (int i = 0; i < f.Count; i++)
            {
                EntityId id = store.Slot(fight, i).Unit;
                if (id.IsNone || !_world.Harm.IsHarmable(id))
                {
                    continue;
                }

                TribeId owner = _world.Entities.Units.Get(id).Owner;
                oneSide &= left == 0 || owner == standing;
                left++;
                standing = owner;
            }

            // Only a side left alone on the field is the one standing (a pre-fight given up or both sides still there: nobody).
            if (left == 0 || !oneSide)
            {
                standing = TribeId.Neutral;
            }

            f.Status = FightPhase.Ended;
            if (!standing.IsNeutral)
            {
                _world.CombatStats.FightEnded(standing);
            }

            events.Emit(CombatEvents.Ended(tick, f.Serial, standing, left));
            store.Close(fight);
        }
    }
}
