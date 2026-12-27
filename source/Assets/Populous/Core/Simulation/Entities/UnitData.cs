using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Saving;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// A person (or, from F8, another moving unit): plain data in the units pool, changed by systems by <c>ref</c>.
    /// Positions change only through the registry (<see cref="EntityRegistry.MoveUnit"/>).
    /// </summary>
    public struct UnitData
    {
        /// <summary>Where it is and where it was.</summary>
        public EntityTransform Transform;

        /// <summary>Its unit definition.</summary>
        public DefinitionIndex Definition;

        /// <summary>Its tribe; <see cref="TribeId.Neutral"/> for wild people.</summary>
        public TribeId Owner;

        /// <summary>Health points; starts at <see cref="MaxHealth"/>.</summary>
        public int Health;

        /// <summary>
        /// Its own full health: the definition's life, or a roll of it for types with a life spread. Melee damage scales with
        /// health / this.
        /// </summary>
        public int MaxHealth;

        /// <summary>
        /// Weak: its health was at or below a quarter of its full health when it last healed
        /// (<see cref="Populous.Simulation.Units.UnitHealingSystem"/>): drawn with the white mark.
        /// </summary>
        public bool Weak;

        /// <summary>What its animation shows (for the view only; set through <see cref="UnitPoses"/>).</summary>
        public UnitPose Pose;

        /// <summary>Tick the pose started (the animation phase is counted from it).</summary>
        public long PoseSinceTick;

        /// <summary>Where it walks to; meaningful only while <see cref="Pose"/> is <see cref="UnitPose.Walking"/>.</summary>
        public WorldCoord Destination;

        /// <summary>Selected by its owner (plan F6, D1). Written only by <see cref="SelectionModel"/>, through commands.</summary>
        public bool Selected;

        /// <summary>The owner's command groups this unit belongs to. Written only by <see cref="SelectionModel"/>.</summary>
        public CommandGroupMask Groups;

        /// <summary>Movement state (plan F7.7; shared with vehicles).</summary>
        public Populous.Simulation.Movement.MoverState Movement;

        /// <summary>What it is doing (plan F8.2). Written by the activity machine and handlers only.</summary>
        public Populous.Simulation.Behaviours.UnitActivity Activity;

        /// <summary>Its tick within each original turn (plan F8, D4): set at creation from a rolling counter.</summary>
        public byte TurnSeed;

        /// <summary>Wood it carries, in whole units (1 = one original load; plan F8, D17, D18).</summary>
        public int CarriedWood;

        /// <summary>Hunger and thirst of a wild person (plan F8, D12); unused by others.</summary>
        public Populous.Simulation.Behaviours.WildNeeds Needs;

        /// <summary>
        /// The building it is inside (plan F9.9, D13) or the vehicle it rides (plan F12, D3; told apart by the id's kind), or
        /// none. A building's occupant is out of the spatial index and of movement, hidden, and comes back out at the door; a
        /// rider stays in the index at its seat (seen, picked, shot at) but out of movement.
        /// </summary>
        public EntityId Inside;

        /// <summary>
        /// Its seat while it rides a vehicle (<see cref="Inside"/> is a vehicle; plan F12.1.2, D3): 0 = the driver. Meaningless
        /// otherwise. Written only by <see cref="Vehicles.VehicleCrew"/>.
        /// </summary>
        public byte Seat;

        /// <summary>
        /// The order it took a vehicle for by itself (the original <c>CURR_COMMAND_NOT_USE_VEHICLES</c>): while it rides for
        /// it, the vehicle lets it out near the goal; once off, it walks the rest of that order without taking one again. None
        /// otherwise.
        /// </summary>
        public Populous.Simulation.Orders.OrderHandle VehicleOrder;

        /// <summary>True while it rides a vehicle (plan F12, D3): on the map at its seat, out of movement.</summary>
        public readonly bool InVehicle => Inside.Kind == EntityKind.Vehicle;

        /// <summary>True while it is inside a building (plan F9.9, D13): hidden, out of the map and of movement.</summary>
        public readonly bool InBuilding => Inside.Kind == EntityKind.Building;

        /// <summary>Timed statuses (plan F10.4): four slots and the cached modifier mask.</summary>
        public Populous.Simulation.Statuses.StatusSlots Statuses;

        /// <summary>Alive, death pending or dying (<see cref="Units.UnitLife"/>). Written only by <see cref="Units.LifeMachine"/>.</summary>
        public Populous.Simulation.Units.UnitLife Life;

        /// <summary>Death definition index + 1 while dying or pending (0 = none), plan F10.5. Written only by <see cref="Units.LifeMachine"/>.</summary>
        public ushort DeathPlusOne;

        /// <summary>Turns left before a dying unit is released.</summary>
        public short DyingTurns;

        /// <summary>Tribe that killed it (while dying).</summary>
        public TribeId Killer;

        /// <summary>Turns left of the smoke trail fire left on it (<see cref="Populous.Simulation.Units.SmokeTrails"/>).</summary>
        public byte SmokeTurns;

        /// <summary>
        /// Turns before a ranged unit may shoot again (<see cref="Populous.Simulation.Combat.RangedAttack"/>); 0 = ready.
        /// </summary>
        public byte ShotRecharge;

        /// <summary>
        /// Who a ranged unit hit by a shot shoots back at when it lands (<see cref="Populous.Simulation.Combat.ReturnFire"/>),
        /// or none.
        /// </summary>
        public EntityId ReturnFireAt;

        /// <summary>
        /// The tribe a spy has disguised itself as (<see cref="Populous.Simulation.Combat.Disguise"/>), or neutral when it
        /// shows its own.
        /// </summary>
        public TribeId DisguisedAs;

        /// <summary>Turns before its disguise shows (<c>SPY_DISGUISE_DELAY</c> 63); it shows its own tribe until
        /// then.</summary>
        public byte DisguiseTurns;

        /// <summary>
        /// Jumped off a vehicle and not yet on land: it does not drown on a coast cell meanwhile.
        /// </summary>
        public bool WadingAshore;

        /// <summary>
        /// Ticks left of the hop onto its seat after boarding (in the original: each turn a share of the way to the seat and of
        /// the turn to the vehicle's heading, with a lift); 0 = seated.
        /// </summary>
        public ushort HopTicks;

        /// <summary>
        /// Converted and not yet sent home: once it has waited <c>behaviour.homecoming.idleTurns</c> it walks to its tribe's
        /// nearest guard tower or its site (<see cref="Units.Homecoming"/>).
        /// </summary>
        public bool GoesHome;

        /// <summary>
        /// The unit turn from which its wait sends it home or to build (<see cref="Units.IdleTasks"/>; set when it starts waiting);
        /// 0 = nothing to do by itself.
        /// </summary>
        public long IdleDueTurn;

        /// <summary>
        /// While it stands unable to reach its goal (<see cref="Movement.MoveStatus.Unreachable"/>): the counter that grows
        /// until it starts to hurt (<see cref="Populous.Simulation.Units.NavFailed"/>). 0 otherwise.
        /// </summary>
        public short NavFailedCounter;

        /// <summary>
        /// The cell (+1; 0 none) where <see cref="NavFailedCounter"/> started: a new order does not clear the counter until the
        /// unit has walked out of it (re-ordering must not keep a trapped unit alive; navigation stalls C6).
        /// </summary>
        public int NavFailedCell;

        /// <summary>The cell (+1) the stall watch counts in (<see cref="Populous.Simulation.Units.NavFailed.WatchStall"/>).</summary>
        public int StallCell;

        /// <summary>Turns spent in <see cref="StallCell"/> trying to get somewhere else.</summary>
        public ushort StallTurns;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            Transform.WriteState(writer);
            writer.Add(Definition);
            writer.Add(Owner);
            writer.Add(Health);
            writer.Add(MaxHealth);
            writer.Add(Weak);
            writer.Add((byte)Pose);
            writer.Add(PoseSinceTick);
            writer.Add(Destination);
            writer.Add(Selected);
            writer.Add(Groups);
            Movement.WriteState(writer);
            Activity.WriteState(writer);
            writer.Add(TurnSeed);
            writer.Add(CarriedWood);
            Needs.WriteState(writer);
            writer.Add(Inside);
            writer.Add(Seat);
            writer.Add(VehicleOrder);
            Statuses.WriteState(writer);
            writer.Add((byte)Life);
            writer.Add(DeathPlusOne);
            writer.Add((ushort)DyingTurns);
            writer.Add(Killer);
            writer.Add(SmokeTurns);
            writer.Add(ShotRecharge);
            writer.Add(ReturnFireAt);
            writer.Add(DisguisedAs);
            writer.Add(DisguiseTurns);
            writer.Add(WadingAshore);
            writer.Add(HopTicks);
            writer.Add(GoesHome);
            writer.Add(IdleDueTurn);
            writer.Add((ushort)NavFailedCounter);
            writer.Add(NavFailedCell);
            writer.Add(StallCell);
            writer.Add(StallTurns);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Transform.ReadState(reader);
            Definition = reader.ReadDefinitionIndex();
            Owner = reader.ReadTribeId();
            Health = reader.ReadInt();
            MaxHealth = reader.ReadInt();
            Weak = reader.ReadBool();
            Pose = (UnitPose)reader.ReadByte();
            PoseSinceTick = reader.ReadLong();
            Destination = reader.ReadWorldCoord();
            Selected = reader.ReadBool();
            Groups = reader.ReadCommandGroupMask();
            Movement.ReadState(reader);
            Activity.ReadState(reader);
            TurnSeed = reader.ReadByte();
            CarriedWood = reader.ReadInt();
            Needs.ReadState(reader);
            Inside = reader.ReadEntityId();
            Seat = reader.ReadByte();
            VehicleOrder = reader.ReadOrderHandle();
            Statuses.ReadState(reader);
            Life = (Populous.Simulation.Units.UnitLife)reader.ReadByte();
            DeathPlusOne = reader.ReadUShort();
            DyingTurns = (short)reader.ReadUShort();
            Killer = reader.ReadTribeId();
            SmokeTurns = reader.ReadByte();
            ShotRecharge = reader.ReadByte();
            ReturnFireAt = reader.ReadEntityId();
            DisguisedAs = reader.ReadTribeId();
            DisguiseTurns = reader.ReadByte();
            WadingAshore = reader.ReadBool();
            HopTicks = reader.ReadUShort();
            GoesHome = reader.ReadBool();
            IdleDueTurn = reader.ReadLong();
            NavFailedCounter = (short)reader.ReadUShort();
            ushort layout = Populous.Simulation.Saving.WorldLayout.Of(reader);
            NavFailedCell = layout >= Populous.Simulation.Saving.WorldLayout.NavFailedCell ? reader.ReadInt() : 0;
            StallCell = layout >= Populous.Simulation.Saving.WorldLayout.Stall ? reader.ReadInt() : 0;
            StallTurns = layout >= Populous.Simulation.Saving.WorldLayout.Stall ? reader.ReadUShort() : (ushort)0;
        }
    }
}
