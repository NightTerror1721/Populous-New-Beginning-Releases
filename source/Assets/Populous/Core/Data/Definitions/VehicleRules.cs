using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The numbers every vehicle shares: <c>vehicleRules</c> in the definitions, every key optional. Distances in world units,
    /// times in original turns.
    /// </summary>
    public sealed class VehicleRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "maxSeats", "refillWhenMoving", "sinkStep", "sinkPitchStep", "sinkPitchMax", "sinkRemoveDepth", "burstRise", "burstAt",
            "jumpSpeed", "jumpUp", "validDisembarkMaxSpeed", "shareDriverPathWithin", "orderDoneWithin", "boardTurns", "getOnFrames",
            "switchVehicleWithin", "boardOrderMaxDrift", "disembarkTries", "disembarkTryStep", "vehicleUse",
            "autoUseFar", "autoUseNear", "autoUseFarthest", "balloonUnloadWithin", "hutLoneFetchTurns", "hutWorkTurns", "hutWorkRandomTurns",
            "hutWorkAround", "hutLaunchDistance", "landingWithin", "waypointReach", "getOnLift", "shoreSearchCells", "shoreSearchTries",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public VehicleRules(IReadOnlyList<int> values)
            : base("vehicleRules", KeyNames, values)
        {
            if ((uint)DefaultVehicleUse > (uint)VehicleUse.Smart)
            {
                throw new ArgumentException("vehicleRules: vehicleUse must be 0 (never), 1 (original) or 2 (smart)");
            }
        }

        /// <summary>
        /// The original's numbers: 12 seats at most (the 1.5's <c>MAX_NUM_VEHICLE_OCCUPANTS</c>), life refilled while moving or
        /// occupied, sinking 8 / turn with the pitch +8 up to 398 and removed 191 under water, bursting 80 up per turn at
        /// 1,023, riders jump 160 ahead and 60 up, a disembark point is trusted at speed 11 or less, a rider within 440 of the
        /// driver shares his path, a rider's goal is reached within 352, 7 turns of boarding, 4 frames of the get-on pose, a
        /// rider switches vehicle within 568, a board order ends when the vehicle drifts 99 (squared half cells) from where it
        /// was, the disembark point tries 7 more headings 256 apart; no tribe's people use vehicles by themselves (the
        /// original's human player; its computer did, as <see cref="VehicleUse.Original"/>: a goal more than 100 squared half
        /// cells away: a vehicle within 2,048; a goal not reachable on foot: within 2,048–10,240; every tribe plays by the same
        /// rules); a balloon that carried someone by himself lets him out within 1,040 of his goal; a vehicle hut's lone worker
        /// goes for wood after 80 turns of work, workers work 16 + rand 32 turns within 128 of the work point, a new vehicle
        /// sets off 3,072 away, a boat lets its riders for the land out within 641 of the shore cell it makes for, a vehicle
        /// takes its next waypoint within 576 of the one ahead, a boat looks for a coast cell to rest on up to 16 cells out and
        /// tries 4 of them for a route.
        /// </summary>
        public static VehicleRules Original { get; } = new VehicleRules(new[]
        {
            12, 1, 8, 8, 398, 191, 80, 1023, 160, 60, 11, 440, 352, 7, 4, 568, 99, 7, 256, 0, 100, 2048, 10240, 1040, 80, 16, 32, 128, 3072, 641, 576, 100, 16, 4,
        });

        /// <summary>Most seats any vehicle may have (capacity cap; the crew table's row size).</summary>
        public int MaxSeats => Value(0);

        /// <summary>1 when a vehicle's life refills to full while it moves or carries anyone (the original), 0 never.</summary>
        public int RefillWhenMoving => Value(1);

        /// <summary>Height a sinking boat loses per turn.</summary>
        public int SinkStep => Value(2);

        /// <summary>Pitch a sinking boat gains per turn.</summary>
        public int SinkPitchStep => Value(3);

        /// <summary>Largest pitch of a sinking boat.</summary>
        public int SinkPitchMax => Value(4);

        /// <summary>Depth under the water surface at which a sinking boat is removed.</summary>
        public int SinkRemoveDepth => Value(5);

        /// <summary>Height a bursting balloon (or a boat wrecked on land) rises per turn.</summary>
        public int BurstRise => Value(6);

        /// <summary>Altitude at which it bursts.</summary>
        public int BurstAt => Value(7);

        /// <summary>Speed of a rider's jump out, toward the disembark point.</summary>
        public int JumpSpeed => Value(8);

        /// <summary>Upward speed of that jump.</summary>
        public int JumpUp => Value(9);

        /// <summary>A vehicle at this speed or slower keeps its disembark point valid (faster: cleared).</summary>
        public int ValidDisembarkMaxSpeed => Value(10);

        /// <summary>A rider within this distance of the driver shares the driver's path.</summary>
        public int ShareDriverPathWithin => Value(11);

        /// <summary>A rider's move is done when the vehicle comes this close to its goal.</summary>
        public int OrderDoneWithin => Value(12);

        /// <summary>Turns a vehicle stays still after someone boards.</summary>
        public int BoardTurns => Value(13);

        /// <summary>Frames (turns) of the get-on and get-off poses.</summary>
        public int GetOnFrames => Value(14);

        /// <summary>A rider ordered onto another vehicle this close leaves his own toward it and boards.</summary>
        public int SwitchVehicleWithin => Value(15);

        /// <summary>
        /// A board order ends when the vehicle is farther than this from where it was when the order was given, in the
        /// original's squared half-cell distance with whole cells.
        /// </summary>
        public int BoardOrderMaxDrift => Value(16);

        /// <summary>Headings tried after the first disembark point is not standable.</summary>
        public int DisembarkTries => Value(17);

        /// <summary>Angle steps between those headings (2,048 per turn).</summary>
        public int DisembarkTryStep => Value(18);

        /// <summary>
        /// How every tribe's people use vehicles by themselves unless the tribe's own setting says otherwise (a
        /// <see cref="VehicleUse"/> value; the original's human player: never).
        /// </summary>
        public int DefaultVehicleUse => Value(19);

        /// <summary>
        /// A walker's goal farther than this (the original's squared half-cell distance) makes him look for a vehicle within
        /// <see cref="AutoUseNear"/>.
        /// </summary>
        public int AutoUseFar => Value(20);

        /// <summary>Distance of the nearby vehicle a far walker takes.</summary>
        public int AutoUseNear => Value(21);

        /// <summary>Distance of the vehicle a walker who cannot get there on foot takes.</summary>
        public int AutoUseFarthest => Value(22);

        /// <summary>A balloon carrying someone who took it by himself lets him out this close to his goal.</summary>
        public int BalloonUnloadWithin => Value(23);

        /// <summary>Turns a lone vehicle-hut worker works before it goes for wood.</summary>
        public int HutLoneFetchTurns => Value(24);

        /// <summary>Turns a vehicle-hut worker works at a spot, plus a random part below
        /// <see cref="HutWorkRandomTurns"/>.</summary>
        public int HutWorkTurns => Value(25);

        /// <summary>Random part of a worker's turns at a spot.</summary>
        public int HutWorkRandomTurns => Value(26);

        /// <summary>How far around the work point a worker walks.</summary>
        public int HutWorkAround => Value(27);

        /// <summary>How far from the exit a new vehicle is sent (in the original: 0xc00).</summary>
        public int HutLaunchDistance => Value(28);

        /// <summary>
        /// A boat making for a shore point lets out its riders who go on by land this close to it, on both axes (in the
        /// original: 0x281 sets <c>VF_IN_LANDING_STAGE</c>).
        /// </summary>
        public int LandingWithin => Value(29);

        /// <summary>
        /// How close a vehicle comes to a waypoint of its route before it makes for the next one (in the original: 0x240 for a
        /// driver's path). A boat or balloon turns wide: with the people's 96 it circles a waypoint forever.
        /// </summary>
        public int WaypointReach => Value(30);

        /// <summary>
        /// The top of a boarder's hop over the line to its seat (in the original: +20, +100, +100, +40 over its last 4 frames).
        /// </summary>
        public int GetOnLift => Value(31);

        /// <summary>
        /// Rings of cells a boat searches for a free coast cell to rest on when it is not on one (in the original: a new boat
        /// out of its boathouse, a boat placed in the level).
        /// </summary>
        public int ShoreSearchCells => Value(32);

        /// <summary>Coast cells of that search tested for a route from the boat before it gives up (the original's 4 tries).</summary>
        public int ShoreSearchTries => Value(33);
    }
}
