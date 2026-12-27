using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The original's movement data: the profiles every unit and vehicle uses unless the definitions file says otherwise, the
    /// two vehicles and the profile a unit gets from its role. The importer writes them into <c>game.json</c>; a file without
    /// them reads with these.
    /// </summary>
    public static class MovementDefaults
    {
        private static readonly PushProfile PersonPush = new PushProfile(192, 512, 72, 28, 2, 341, 170, 28, 16, 0, 0, 0);

        /// <summary>People: record 2 (brave) and the other people records (turn 256, constant rolled speed, slope step).</summary>
        public static MovementProfile Person { get; } = Surface("person", MovementDomain.Land, "land", HeightMode.Ground, 256, 25, false,
            new SlopeStep(32, 16, 16, 3), null, PersonPush, AvoidanceGroup.None, 96);

        /// <summary>Wild animals on land (records 1, 3–5, 7, 8: turn 170).</summary>
        public static MovementProfile Creature { get; } = Surface("creature", MovementDomain.Land, "land", HeightMode.Ground, 170, 25, false,
            new SlopeStep(32, 16, 16, 3), null, PersonPush, AvoidanceGroup.None, 96);

        /// <summary>
        /// Boats: record 12 (turn 45, accelerates without slowing on turns, the hull leads the course 10/11 and 7/17 with no
        /// rate cap and leans into the turn by half the lead up to 170, frictions water 18, land 100, air 2, gravity 40; 384
        /// apart).
        /// </summary>
        public static MovementProfile Boat { get; } = Surface("boat", MovementDomain.Sea, "sea", HeightMode.SeaSurface, 45, 0, true,
            null, new BodyTurn(7, 17, 10, 11, true, 2, 170), new PushProfile(192, 512, 18, 100, 2, 341, 170, 28, 16, 0, 0, 0, 40), AvoidanceGroup.Vessels, 384,
            0);

        /// <summary>Balloons: record 13 (turn 170, cruise 200 above ground and 560 over buildings, climb 22, descent 16, roll).</summary>
        public static MovementProfile Balloon { get; } = Air("balloon", 170, true, new FlightProfile(200, 560, 22, 16, 3, 200),
            new BodyTurn(7, 17, 10, 11), new PushProfile(120, 80, 8, 8, 8, 341, 170, 28, 16, 4, 28, 41, 16), AvoidanceGroup.Flyers, 512);

        /// <summary>The angel of death: record 19 (turns at once, never drowned).</summary>
        public static MovementProfile Angel { get; } = Air("angel", 2048, false, new FlightProfile(200, 560, 256, 32, 3, 200), null, null,
            AvoidanceGroup.None, 0);

        /// <summary>The eagle: record 6, flying 100 above the ground.</summary>
        public static MovementProfile Eagle { get; } = Air("eagle", 256, false, new FlightProfile(100, 100, 22, 16, 3, 200), null, null,
            AvoidanceGroup.None, 0);

        /// <summary>Every default profile, in file order.</summary>
        public static IReadOnlyList<MovementProfile> Profiles { get; } = new[] { Person, Creature, Boat, Balloon, Angel, Eagle };

        /// <summary>
        /// The two vehicles (base speed 110 from records 12 and 13; capacity, seats, plan F12.1.1): what a file without
        /// vehicles reads with.
        /// </summary>
        public static IReadOnlyList<VehicleDefinition> Vehicles { get; } = new[]
        {
            VehicleDefinition.OriginalBoat(),
            VehicleDefinition.OriginalBalloon(),
        };

        /// <summary>The profile a unit without one gets: angel for the angel of death, eagle for "eagle", creature for animals, person otherwise.</summary>
        public static string ProfileFor(string unitId, UnitRole role)
        {
            if (unitId == "eagle")
            {
                return Eagle.Id;
            }

            switch (role)
            {
                case UnitRole.AngelOfDeath:
                    return Angel.Id;
                case UnitRole.Creature:
                    return Creature.Id;
                default:
                    return Person.Id;
            }
        }

        private static MovementProfile Surface(string id, MovementDomain domain, string layer, HeightMode height, int turn, int jitter,
            bool accelerates, SlopeStep slope, BodyTurn body, PushProfile push, AvoidanceGroup avoidance, int radius, int turnSlowdown = 55) =>
            new MovementProfile(id, domain, layer, height, turn, jitter, accelerates, turnSlowdown, 4, 56, 22, 10, 6, 150, 17, 72, 0, slope, null, body,
                push, avoidance, radius);

        private static MovementProfile Air(string id, int turn, bool accelerates, FlightProfile flight, BodyTurn body, PushProfile push,
            AvoidanceGroup avoidance, int radius) =>
            new MovementProfile(id, MovementDomain.Air, null, HeightMode.Flight, turn, 0, accelerates, 55, 4, 56, 22, 10, 6, 150, 17, 72, 0,
                null, flight, body, push, avoidance, radius);
    }
}
