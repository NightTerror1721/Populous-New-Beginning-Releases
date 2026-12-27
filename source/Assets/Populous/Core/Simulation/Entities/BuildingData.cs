using Populous.Core.Serialization;
using Populous.Simulation.Saving;

﻿using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>A building: plain data in the buildings pool (plan F9, D5, D6). One entity from plan to removal.</summary>
    public struct BuildingData
    {
        /// <summary>Where it stands; its heading is one of four orientations (multiples of 512 steps).</summary>
        public EntityTransform Transform;

        /// <summary>Its building definition.</summary>
        public DefinitionIndex Definition;

        /// <summary>Its tribe.</summary>
        public TribeId Owner;

        /// <summary>Which look of the definition (the level's variant).</summary>
        public int Variant;

        /// <summary>Plan, construction, active… (plan F9, D5); level buildings are active.</summary>
        public BuildingPhase Phase;

        /// <summary>Construction stage 0 … 3; 4 = complete (plan F9.7).</summary>
        public byte Stage;

        /// <summary>Wood units it holds (toward its cost while a plan or under construction).</summary>
        public int Wood;

        /// <summary>Wood units carriers are bringing.</summary>
        public int WoodIncoming;

        /// <summary>Height its level points are flattened to (the ground at the anchor when placed; plan Q12).</summary>
        public int TargetHeight;

        /// <summary>Spreads its turn-based work over the ticks (like units, plan F8 D4).</summary>
        public byte TurnSeed;

        /// <summary>What its site needed at the last survey (plan F9.7).</summary>
        public Buildings.SiteNeeds SiteNeeds;

        /// <summary>Checks a plan spent without builders (it expires past the rule's limit).</summary>
        public byte IdleChecks;

        /// <summary>True when its fetchers found no wood around.</summary>
        public bool NoWood;

        /// <summary>Growth counter of a hut toward its next brave (plan F9.9; the original's sprog counter).</summary>
        public int SprogCounter;

        /// <summary>Upgrade progress of a hut, 0 … its definition's upgrade turns (plan F9.9).</summary>
        public int UpgradeProgress;

        /// <summary>
        /// Mana its training costs (≤ 0xffff): recomputed by <see cref="Buildings.TrainingWork"/> every
        /// <c>economy.training.everyTurns</c> of the building or when 0; 0 when nobody trains.
        /// </summary>
        public int TrainingNeeded;

        /// <summary>Mana the training holds: fed by <see cref="Buildings.TrainingMana"/>.</summary>
        public int TrainingProgress;

        /// <summary>True while its occupants are worth a trained person (the original's
        /// <c>BF_TRAINING_IN_PROGRESS</c>).</summary>
        public bool TrainingWorking;

        /// <summary>
        /// Wood units stored for the vehicle a vehicle hut makes, up to the vehicle's wood cost: written by
        /// <see cref="Buildings.BuildingWoodConsumers"/> (deliveries) and <see cref="Buildings.VehicleWork"/>.
        /// </summary>
        public int VehicleWood;

        /// <summary>
        /// Workers of a vehicle hut on its last turn: it takes wood only while it has some. Written by
        /// <see cref="Buildings.VehicleWork"/>.
        /// </summary>
        public byte VehicleWorkers;

        /// <summary>True once <c>vehicle.hut-started</c> was told for the vehicle in progress (cleared when it is made).</summary>
        public bool VehicleStarted;

        /// <summary>Units walking in with an enter order (plan F9.9): they count against the room.</summary>
        public byte OccupantsIncoming;

        /// <summary>Damage meter (plan F9.11, D15): at the definition's damage limit it costs one unit of wood.</summary>
        public int DamageMeter;

        /// <summary>
        /// Doomed: its damage meter grows every turn until it falls apart, as a defeated tribe's buildings do. Set on a
        /// building whose door a dug water channel left off land.
        /// </summary>
        public bool Doomed;

        /// <summary>The ground under it changed: <c>buildings.ground</c> checks and settles it (plan F9.11, D23).</summary>
        public bool Uneven;

        /// <summary>Level points under water at the last ground check.</summary>
        public short WaterPoints;

        /// <summary>
        /// The water countdown: set to <c>economy.ground.waterGraceTurns</c> when the count of level points under water
        /// changes, then down a check while above 1; while it is 2 or more the settle leaves the points at sea level where they
        /// are.
        /// </summary>
        public byte WaterGrace;

        /// <summary>Why it is collapsing.</summary>
        public CollapseCause CollapseCause;

        /// <summary>Turns left before a collapsing building is removed.</summary>
        public short CollapseTurns;

        /// <summary>
        /// Dismantle mode: its braves' build and go-in orders become dismantle orders
        /// (<see cref="Buildings.BuildingDismantle"/>).
        /// </summary>
        public bool DismantleMode;

        /// <summary>
        /// Repair delay: set to <c>economy.damage.repairDelay</c> when fire, the damage meter or a whirlwind takes its wood,
        /// counted down a turn while above 1; dismantlers take nothing while it is above 1.
        /// </summary>
        public ushort RepairDelay;

        /// <summary>
        /// True while it burns (the original's state 4). Written only by <see cref="Buildings.BuildingMachine"/> (for
        /// <see cref="Fire.Ignition"/>: lit, burnt out); housing, growth and occupants read it.
        /// </summary>
        public bool OnFire;

        /// <summary>
        /// True while a finished building that damage stopped is under construction again (<c>economy.damage.damagedStopsWorking</c>,
        /// <see cref="Buildings.BuildingDamage.StopWorking"/>): a repair, not a new building, so its completion keeps its growth
        /// counter and is not announced (<see cref="Buildings.BuildingMachine.Complete"/>), it still counts as built for placement and
        /// the AI repairs it. Written only by <see cref="Buildings.BuildingMachine"/>.
        /// </summary>
        public bool Repairing;

        /// <summary>
        /// Turns left for a finished building's crew to step off and face it before their orders end; 0 = no crew closing.
        /// Written only by <see cref="Buildings.BuildingMachine"/>.
        /// </summary>
        public byte CloseTurns;

        /// <summary>
        /// Turns it stays "under attack" after a person's blow (not while it burns); a prison's shaman paces faster meanwhile
        /// (plan F11.12). Set by <see cref="Buildings.BuildingDamage.MarkAttacked"/>, counted down by
        /// <see cref="Buildings.BuildingDamageSystem"/>.
        /// </summary>
        public byte AttackedTurns;

        /// <summary>
        /// Turns its door stays busy: the door queue's head waits for 0 (set by the head going in and by anyone coming out).
        /// Counted down by <see cref="Buildings.BuildingDamageSystem"/>.
        /// </summary>
        public byte DoorBusyTurns;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            Transform.WriteState(writer);
            writer.Add(Definition);
            writer.Add(Owner);
            writer.Add(Variant);
            writer.Add((byte)Phase);
            writer.Add(Stage);
            writer.Add(Wood);
            writer.Add(WoodIncoming);
            writer.Add(TargetHeight);
            writer.Add(TurnSeed);
            writer.Add((byte)SiteNeeds);
            writer.Add(IdleChecks);
            writer.Add(NoWood);
            writer.Add(SprogCounter);
            writer.Add(UpgradeProgress);
            writer.Add(TrainingNeeded);
            writer.Add(TrainingProgress);
            writer.Add(TrainingWorking);
            writer.Add(VehicleWood);
            writer.Add(VehicleWorkers);
            writer.Add(VehicleStarted);
            writer.Add(OccupantsIncoming);
            writer.Add(DamageMeter);
            writer.Add(Doomed);
            writer.Add(Uneven);
            writer.Add((ushort)WaterPoints);
            writer.Add(WaterGrace);
            writer.Add((byte)CollapseCause);
            writer.Add((ushort)CollapseTurns);
            writer.Add(DismantleMode);
            writer.Add(RepairDelay);
            writer.Add(OnFire);
            writer.Add(Repairing);
            writer.Add(CloseTurns);
            writer.Add(AttackedTurns);
            writer.Add(DoorBusyTurns);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Transform.ReadState(reader);
            Definition = reader.ReadDefinitionIndex();
            Owner = reader.ReadTribeId();
            Variant = reader.ReadInt();
            Phase = (BuildingPhase)reader.ReadByte();
            Stage = reader.ReadByte();
            Wood = reader.ReadInt();
            WoodIncoming = reader.ReadInt();
            TargetHeight = reader.ReadInt();
            TurnSeed = reader.ReadByte();
            SiteNeeds = (Populous.Simulation.Buildings.SiteNeeds)reader.ReadByte();
            IdleChecks = reader.ReadByte();
            NoWood = reader.ReadBool();
            SprogCounter = reader.ReadInt();
            UpgradeProgress = reader.ReadInt();
            TrainingNeeded = reader.ReadInt();
            TrainingProgress = reader.ReadInt();
            TrainingWorking = reader.ReadBool();
            VehicleWood = reader.ReadInt();
            VehicleWorkers = reader.ReadByte();
            VehicleStarted = reader.ReadBool();
            OccupantsIncoming = reader.ReadByte();
            DamageMeter = reader.ReadInt();
            Doomed = reader.ReadBool();
            Uneven = reader.ReadBool();
            WaterPoints = (short)reader.ReadUShort();
            WaterGrace = reader.ReadByte();
            CollapseCause = (CollapseCause)reader.ReadByte();
            CollapseTurns = (short)reader.ReadUShort();
            DismantleMode = reader.ReadBool();
            RepairDelay = reader.ReadUShort();
            OnFire = reader.ReadBool();
            Repairing = Populous.Simulation.Saving.WorldLayout.Of(reader) >= Populous.Simulation.Saving.WorldLayout.Repairing && reader.ReadBool();
            CloseTurns = reader.ReadByte();
            AttackedTurns = reader.ReadByte();
            DoorBusyTurns = reader.ReadByte();
        }
    }
}
