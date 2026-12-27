using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Squads
{
    /// <summary>
    /// A group of units that moves and fights together for the task that owns it (plan F15.8a, design module <c>squads</c>,
    /// part <c>Squad</c>). Its members are the units the task claims; the squad keeps where it gathers, where it goes, where
    /// home is and the strength it left with (for retreat).
    /// </summary>
    public struct Squad
    {
        /// <summary>The task that owns the squad (its members are that task's claims).</summary>
        public AiTaskId Task;

        /// <summary>What the squad is for.</summary>
        public SquadRole Role;

        /// <summary>Where it is in its run.</summary>
        public SquadState State;

        /// <summary>The rally point.</summary>
        public WorldCoord Rally;

        /// <summary>Where it goes and fights.</summary>
        public WorldCoord Target;

        /// <summary>The building or unit it attacks, or none for an area.</summary>
        public EntityId TargetEntity;

        /// <summary>The tribe it fights.</summary>
        public TribeId Enemy;

        /// <summary>It does not leave the rally point before this tick (<c>telegraphTime</c>).</summary>
        public long HoldUntil;

        /// <summary>The valuable enemy its focus-fire members were last sent at (micro), or none.</summary>
        public EntityId Focus;

        /// <summary>Tick the focus-fire members, or a marching squad at the enemies it met, were last sent.</summary>
        public long FocusTick;

        /// <summary>Where it retreats to.</summary>
        public WorldCoord Home;

        /// <summary>Group strength (Valuation: dps x health, current health) when it left the rally point.</summary>
        public long StartStrength;

        /// <summary>Tick it entered <see cref="State"/>.</summary>
        public long Since;

        /// <summary>True once the current state's orders were sent.</summary>
        public bool Ordered;

        /// <summary>Centre of the members at the last step (plan F15.9c: where the shaman follows).</summary>
        public WorldCoord Centre;

        /// <summary>The shaman goes with this squad (<c>shamanJoins</c>), standoff cells behind <see cref="Centre"/>.</summary>
        public bool WithShaman;

        /// <summary>An opener spell is planned on the target before the troops go in.</summary>
        public bool HasOpener;

        /// <summary>The opener (spell book index) when <see cref="HasOpener"/>.</summary>
        public int Opener;

        /// <summary>The opener's cast count when it was planned (a higher count = it was cast).</summary>
        public int OpenerCasts;

        /// <summary>Tick until which the troops hold outside the opener's danger zone once it was cast; 0 = not cast yet.</summary>
        public long OpenerUntil;

        /// <summary>The opener was cast and its danger is over, or it was given up.</summary>
        public bool OpenerDone;

        /// <summary>Release and buff spells planned for the wave (bit = spell book index below 64; plan F15.9d).</summary>
        public long SpellPlan;

        /// <summary>The planned spells already sent to the shaman (bits as <see cref="SpellPlan"/>).</summary>
        public long SpellSent;
        /// <summary>How the wave reaches the target: Foot (walk, also over a land bridge), Boat or Balloon (plan F15.10b).</summary>
        public Operations.AttackMode Mode;
        /// <summary>Where a Boat wave's riders go ashore (the landing coast point's land side); the target for a Balloon wave.</summary>
        public WorldCoord Landing;
        /// <summary>Ride deadline: past it the riders are told to get off; past a second one the wave is given up.</summary>
        public long RideUntil;
        /// <summary>Ride deadlines passed so far (0-2).</summary>
        public int RideLate;
        /// <summary>No Regroup before this tick: set when a Regroup timed out, so a squad that cannot close up marches on.</summary>
        public long RegroupAfter;
        /// <summary>Last tick the squad's fighters were sent at an enemy preacher holding some of its members.</summary>
        public long PreacherTick;
        /// <summary>Where the opener is cast: the target or the enemy base centre, whichever it is worth more at.</summary>
        public WorldCoord OpenerAt;
        /// <summary>The leader's distance to the target (units) at the last stop: the next stop comes <see cref="SquadRoute.StopEveryCells"/> nearer.</summary>
        public long LastStopDistance;
        /// <summary>The squad reached the staging stop (outside the enemy's reaction range, SquadRoute.StagingMinCells).</summary>
        public bool Staged;
        /// <summary>A regroup at a stop lasts at least until this tick (the staging hold).</summary>
        public long StopUntil;
        /// <summary>Tick of the last order to idle members in the current state (resent at most every <see cref="SquadRunner.ResendTicks"/>).</summary>
        public long OrderTick;
        /// <summary>
        /// A Boat or Balloon wave that retreats from a land it cannot walk home from: it boards again at its landing and rides
        /// home; once ashore it walks the rest of the retreat.
        /// </summary>
        public bool Homeward;
        /// <summary>The wave cannot get home (no walk, no vehicle to board): it no longer retreats and fights on.</summary>
        public bool NoRetreat;

        /// <summary>Last tick a marching squad got nearer its target (watchdog; 0 = not measured yet).</summary>
        public long ProgressTick;

        /// <summary>Nearest the squad's centre got to the target in the current march (units).</summary>
        public long BestDistance;

        /// <summary>Last tick the engaged target building lost wood (watchdog; 0 = not measured yet).</summary>
        public long StallTick;

        /// <summary>The engaged target building's wood at <see cref="StallTick"/>.</summary>
        public int StallWood;

        /// <summary>Tick the engaged squad split into detachments (detachSize; 0 = not yet).</summary>
        public long DetachTick;

        /// <summary>The enemy's base centre as the tribe knew it when the march began (<see cref="KnowsBase"/>; attack plan Q4).</summary>
        public WorldCoord EnemyBase;

        /// <summary>The march knows <see cref="EnemyBase"/>: the staging stop keeps outside its reaction range.</summary>
        public bool KnowsBase;

        /// <summary>A chased person who outran the squad (huntRemnant): not chased again before
        /// <see cref="EscapedUntil"/>.</summary>
        public EntityId Escaped;

        /// <summary>Tick until which <see cref="Escaped"/> is passed over.</summary>
        public long EscapedUntil;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Task);
            writer.Add((byte)Role);
            writer.Add((byte)State);
            writer.Add(Rally);
            writer.Add(Target);
            writer.Add(TargetEntity);
            writer.Add(Enemy);
            writer.Add(HoldUntil);
            writer.Add(Focus);
            writer.Add(FocusTick);
            writer.Add(Home);
            writer.Add(StartStrength);
            writer.Add(Since);
            writer.Add(Ordered);
            writer.Add(Centre);
            writer.Add(WithShaman);
            writer.Add(HasOpener);
            writer.Add(Opener);
            writer.Add(OpenerCasts);
            writer.Add(OpenerUntil);
            writer.Add(OpenerDone);
            writer.Add(SpellPlan);
            writer.Add(SpellSent);
            writer.Add((byte)Mode);
            writer.Add(Landing);
            writer.Add(RideUntil);
            writer.Add(RideLate);
            writer.Add(RegroupAfter);
            writer.Add(PreacherTick);
            writer.Add(OpenerAt);
            writer.Add(LastStopDistance);
            writer.Add(Staged);
            writer.Add(StopUntil);
            writer.Add(OrderTick);
            writer.Add(Homeward);
            writer.Add(NoRetreat);
            writer.Add(ProgressTick);
            writer.Add(BestDistance);
            writer.Add(StallTick);
            writer.Add(StallWood);
            writer.Add(DetachTick);
            writer.Add(EnemyBase);
            writer.Add(KnowsBase);
            writer.Add(Escaped);
            writer.Add(EscapedUntil);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote with the AI save layout <paramref name="version"/> (1: before
        /// <see cref="Escaped"/>).</summary>
        internal void ReadState(StateReader reader, ushort version)
        {
            Task = reader.ReadAiTaskId();
            Role = (Populous.AI.Squads.SquadRole)reader.ReadByte();
            State = (Populous.AI.Squads.SquadState)reader.ReadByte();
            Rally = reader.ReadWorldCoord();
            Target = reader.ReadWorldCoord();
            TargetEntity = reader.ReadEntityId();
            Enemy = reader.ReadTribeId();
            HoldUntil = reader.ReadLong();
            Focus = reader.ReadEntityId();
            FocusTick = reader.ReadLong();
            Home = reader.ReadWorldCoord();
            StartStrength = reader.ReadLong();
            Since = reader.ReadLong();
            Ordered = reader.ReadBool();
            Centre = reader.ReadWorldCoord();
            WithShaman = reader.ReadBool();
            HasOpener = reader.ReadBool();
            Opener = reader.ReadInt();
            OpenerCasts = reader.ReadInt();
            OpenerUntil = reader.ReadLong();
            OpenerDone = reader.ReadBool();
            SpellPlan = reader.ReadLong();
            SpellSent = reader.ReadLong();
            Mode = (Populous.AI.Operations.AttackMode)reader.ReadByte();
            Landing = reader.ReadWorldCoord();
            RideUntil = reader.ReadLong();
            RideLate = reader.ReadInt();
            RegroupAfter = reader.ReadLong();
            PreacherTick = reader.ReadLong();
            OpenerAt = reader.ReadWorldCoord();
            LastStopDistance = reader.ReadLong();
            Staged = reader.ReadBool();
            StopUntil = reader.ReadLong();
            OrderTick = reader.ReadLong();
            Homeward = reader.ReadBool();
            NoRetreat = reader.ReadBool();
            ProgressTick = reader.ReadLong();
            BestDistance = reader.ReadLong();
            StallTick = reader.ReadLong();
            StallWood = reader.ReadInt();
            DetachTick = reader.ReadLong();
            EnemyBase = reader.ReadWorldCoord();
            KnowsBase = reader.ReadBool();
            Escaped = version >= 2 ? reader.ReadEntityId() : EntityId.None;
            EscapedUntil = version >= 2 ? reader.ReadLong() : 0;
        }
    }
}
