using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A vehicle kind (plan F7, D21; F12.1.1): its movement profile, base speed and arrival, and its crew data — how many ride,
    /// where they sit, how long it lasts, what it costs and how people get on and off. Every number is data: a third vehicle
    /// is one more definition.
    /// </summary>
    public sealed class VehicleDefinition : IEquatable<VehicleDefinition>
    {
        /// <summary>The death look of a boat: it sinks on water (wrecked on land).</summary>
        public const string SinkDeath = "sink";

        /// <summary>The death look of a balloon: it rises and bursts.</summary>
        public const string BurstDeath = "burst";

        private static readonly VehicleSeat[] NoSeats = Array.Empty<VehicleSeat>();
        private readonly VehicleSeat[] _seats;

        /// <summary>A vehicle.</summary>
        /// <exception cref="ArgumentException">An invalid id, a negative value, or more passengers than seats.</exception>
        public VehicleDefinition(string id, string movement, int speed, string arrival, int capacity, int life, int woodCost = 0,
            IReadOnlyList<VehicleSeat> seats = null, int boardReach = 0, int disembarkAhead = 512, int disembarkRetryAhead = 768,
            string cursor = null, string death = null, string wreckEffect = null)
        {
            Id = DefinitionId.Require(id, "vehicle");
            Movement = DefinitionId.Require(movement, "movement profile");
            Speed = DefinitionId.NotNegative(speed, id, "speed");
            Arrival = string.IsNullOrEmpty(arrival) ? "stop-at-goal" : DefinitionId.Require(arrival, "arrival rule");
            Capacity = DefinitionId.NotNegative(capacity, id, "capacity");
            Life = DefinitionId.NotNegative(life, id, "life");
            WoodCost = DefinitionId.NotNegative(woodCost, id, "woodCost");
            BoardReach = DefinitionId.NotNegative(boardReach, id, "boardReach");
            DisembarkAhead = DefinitionId.NotNegative(disembarkAhead, id, "disembarkAhead");
            DisembarkRetryAhead = DefinitionId.NotNegative(disembarkRetryAhead, id, "disembarkRetryAhead");
            Cursor = string.IsNullOrEmpty(cursor) ? null : DefinitionId.Require(cursor, "cursor");
            Death = string.IsNullOrEmpty(death) ? SinkDeath : DefinitionId.Require(death, "death");
            WreckEffect = string.IsNullOrEmpty(wreckEffect) ? null : DefinitionId.Require(wreckEffect, "wreck effect");
            if (seats == null || seats.Count == 0)
            {
                _seats = NoSeats;
            }
            else
            {
                _seats = new VehicleSeat[seats.Count];
                for (int i = 0; i < _seats.Length; i++)
                {
                    _seats[i] = seats[i];
                }

                if (capacity > _seats.Length)
                {
                    throw new ArgumentException(id + ": capacity " + capacity + " but only " + _seats.Length + " seats");
                }
            }
        }

        /// <summary>"boat", "balloon".</summary>
        public string Id { get; }

        /// <summary>Movement profile id.</summary>
        public string Movement { get; }

        /// <summary>Cruise speed, world units per turn (the record's base speed).</summary>
        public int Speed { get; }

        /// <summary>Arrival rule id (F7.11).</summary>
        public string Arrival { get; }

        /// <summary>Most riders at once (the original: boat 5, balloon 2).</summary>
        public int Capacity { get; }

        /// <summary>Life (the original's 5,000): its health and the turns an unused vehicle lasts, one counter (plan F12, D5).</summary>
        public int Life { get; }

        /// <summary>Wood units its hut stores before it comes out (boat 4, balloon 3).</summary>
        public int WoodCost { get; }

        /// <summary>
        /// Where riders sit, in boarding order (seat 0 = the driver). None: every rider sits at the vehicle's centre. There may be
        /// more seats than <see cref="Capacity"/> (the boat's table has six).
        /// </summary>
        public IReadOnlyList<VehicleSeat> Seats => _seats;

        /// <summary>
        /// How close a person must come to board: per axis to the disembark point of a vessel, or straight to a flying vehicle
        /// plus 56 (the original: boat 311, balloon 56).
        /// </summary>
        public int BoardReach { get; }

        /// <summary>Distance ahead of the vehicle of its disembark point away from a shore (boat 512, balloon 1,024).</summary>
        public int DisembarkAhead { get; }

        /// <summary>Distance of the further headings tried when that point is not standable (boat 768, balloon 1,024).</summary>
        public int DisembarkRetryAhead { get; }

        /// <summary>The pointer's look when a board order would be given on it ("board-boat"), or null for the default.</summary>
        public string Cursor { get; }

        /// <summary>How it dies: <see cref="SinkDeath"/> or <see cref="BurstDeath"/>.</summary>
        public string Death { get; }

        /// <summary>
        /// Effect spawned where it is wrecked (a boat on land), or null for none (a sunk boat makes none).
        /// </summary>
        public string WreckEffect { get; }

        /// <summary>The original's boat (constants on top).</summary>
        public static VehicleDefinition OriginalBoat(int life = 5000, int woodCost = 4) => new VehicleDefinition("boat", "boat", 110, "stop-at-goal", 5,
            life, woodCost, new[]
            {
                new VehicleSeat(-40, -128, 48), new VehicleSeat(-40, -64, 48), new VehicleSeat(-40, -16, 48), new VehicleSeat(-40, 64, 48),
                new VehicleSeat(-40, 128, 48), new VehicleSeat(-40, 0, 48),
            }, 311, 512, 768, "board-boat", SinkDeath, "boat-wreck");

        /// <summary>The original's balloon (constants on top).</summary>
        public static VehicleDefinition OriginalBalloon(int life = 5000, int woodCost = 3) => new VehicleDefinition("balloon", "balloon", 110,
            "stop-at-goal", 2, life, woodCost, new[] { new VehicleSeat(0, -64, 60), new VehicleSeat(0, 64, 60) }, 56, 1024, 1024,
            "board-balloon", BurstDeath, "balloon-burst");

        /// <inheritdoc />
        public bool Equals(VehicleDefinition other)
        {
            if (other == null || Id != other.Id || Movement != other.Movement || Speed != other.Speed || Arrival != other.Arrival
                || Capacity != other.Capacity || Life != other.Life || WoodCost != other.WoodCost || BoardReach != other.BoardReach
                || DisembarkAhead != other.DisembarkAhead || DisembarkRetryAhead != other.DisembarkRetryAhead || Cursor != other.Cursor
                || Death != other.Death || WreckEffect != other.WreckEffect || _seats.Length != other._seats.Length)
            {
                return false;
            }

            for (int i = 0; i < _seats.Length; i++)
            {
                if (!_seats[i].Equals(other._seats[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as VehicleDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => Id.GetHashCode() ^ Speed;
    }
}
