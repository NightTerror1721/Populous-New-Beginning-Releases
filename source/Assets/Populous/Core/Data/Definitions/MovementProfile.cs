using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// How one kind of mover moves (plan F7, D19–D25), in the original's units per game turn (MovementStats converts
    /// them). Referenced by id from unit and vehicle definitions; a new kind of mover is a new profile.
    /// </summary>
    public sealed class MovementProfile : IEquatable<MovementProfile>
    {
        /// <summary>A profile.</summary>
        /// <exception cref="ArgumentException">An invalid id, a surface profile without a layer, an air profile with one or without flight data.</exception>
        public MovementProfile(string id, MovementDomain domain, string layer, HeightMode height, int turnRate, int speedJitterPercent,
            bool accelerates, int turnSlowdownAngle, int turnSlowdownDivisor, int accelerateNumerator, int brakeNumerator,
            int minMovingSpeed, int stopSpeed, int catchUpPercent, int groupPaceNumerator, int groupPlaceSlack, int maxHeightStep,
            SlopeStep slope, FlightProfile flight, BodyTurn body, PushProfile push, AvoidanceGroup avoidance, int avoidanceRadius)
        {
            Id = DefinitionId.Require(id, "movement profile");
            if (domain == MovementDomain.Air ? layer != null : string.IsNullOrEmpty(layer))
            {
                string problem = domain == MovementDomain.Air ? "an air profile has no layer" : "a land or sea profile needs a layer";
                throw new ArgumentException("movement profile \"" + id + "\": " + problem);
            }

            if (domain == MovementDomain.Air && flight == null)
            {
                throw new ArgumentException("movement profile \"" + id + "\": an air profile needs flight data");
            }

            if (domain != MovementDomain.Land && slope != null)
            {
                throw new ArgumentException("movement profile \"" + id + "\": only land profiles have a slope step");
            }

            if (turnRate < 1 || turnSlowdownDivisor < 1)
            {
                throw new ArgumentException("movement profile \"" + id + "\": turnRate and turnSlowdownDivisor must be at least 1");
            }

            Domain = domain;
            Layer = layer;
            Height = height;
            TurnRate = turnRate;
            SpeedJitterPercent = DefinitionId.NotNegative(speedJitterPercent, id, "speedJitterPercent");
            Accelerates = accelerates;
            TurnSlowdownAngle = DefinitionId.NotNegative(turnSlowdownAngle, id, "turnSlowdownAngle");
            TurnSlowdownDivisor = turnSlowdownDivisor;
            AccelerateNumerator = DefinitionId.NotNegative(accelerateNumerator, id, "accelerateNumerator");
            BrakeNumerator = DefinitionId.NotNegative(brakeNumerator, id, "brakeNumerator");
            MinMovingSpeed = DefinitionId.NotNegative(minMovingSpeed, id, "minMovingSpeed");
            StopSpeed = DefinitionId.NotNegative(stopSpeed, id, "stopSpeed");
            CatchUpPercent = DefinitionId.NotNegative(catchUpPercent, id, "catchUpPercent");
            GroupPaceNumerator = DefinitionId.NotNegative(groupPaceNumerator, id, "groupPaceNumerator");
            GroupPlaceSlack = DefinitionId.NotNegative(groupPlaceSlack, id, "groupPlaceSlack");
            MaxHeightStep = DefinitionId.NotNegative(maxHeightStep, id, "maxHeightStep");
            Slope = slope;
            Flight = flight;
            Body = body;
            Push = push;
            Avoidance = avoidance;
            AvoidanceRadius = DefinitionId.NotNegative(avoidanceRadius, id, "avoidanceRadius");
        }

        /// <summary>"person", "creature", "boat", "balloon", "angel", "eagle"…</summary>
        public string Id { get; }

        /// <summary>Land, sea or air.</summary>
        public MovementDomain Domain { get; }

        /// <summary>Navigation layer id ("land", "sea"); null for air.</summary>
        public string Layer { get; }

        /// <summary>How the height is set.</summary>
        public HeightMode Height { get; }

        /// <summary>Most steps (of 2,048) the move direction turns per turn.</summary>
        public int TurnRate { get; }

        /// <summary>Random extra speed rolled per order, in percent of the base speed (25).</summary>
        public int SpeedJitterPercent { get; }

        /// <summary>False: a constant rolled speed (people, creatures); true: accelerate and brake (vehicles).</summary>
        public bool Accelerates { get; }

        /// <summary>Turn left (steps) above which an accelerating mover slows down (55; 0 = never).</summary>
        public int TurnSlowdownAngle { get; }

        /// <summary>Speed divisor while turning more than <see cref="TurnSlowdownAngle"/> (4).</summary>
        public int TurnSlowdownDivisor { get; }

        /// <summary>Acceleration factor per turn, /32 (56).</summary>
        public int AccelerateNumerator { get; }

        /// <summary>Braking factor per turn, /32 (22).</summary>
        public int BrakeNumerator { get; }

        /// <summary>Speed an accelerating mover starts from (10).</summary>
        public int MinMovingSpeed { get; }

        /// <summary>Speed under which a braking mover stops (6).</summary>
        public int StopSpeed { get; }

        /// <summary>Formation catch-up speed in percent of the member's base (150).</summary>
        public int CatchUpPercent { get; }

        /// <summary>Formation pace, /16 of the first member's base speed (17).</summary>
        public int GroupPaceNumerator { get; }

        /// <summary>Distance from its place above which a member catches up (72).</summary>
        public int GroupPlaceSlack { get; }

        /// <summary>Largest height difference walked; 0 = the rules' walkable step.</summary>
        public int MaxHeightStep { get; }

        /// <summary>Speed per step on slopes (land only), or null.</summary>
        public SlopeStep Slope { get; }

        /// <summary>Flight height data (air only).</summary>
        public FlightProfile Flight { get; }

        /// <summary>A body that lags the move direction, or null (body = move direction).</summary>
        public BodyTurn Body { get; }

        /// <summary>Push caps, frictions and spin, or null (not pushable).</summary>
        public PushProfile Push { get; }

        /// <summary>Who this mover keeps apart from.</summary>
        public AvoidanceGroup Avoidance { get; }

        /// <summary>Distance kept from the others of its avoidance group (walkers 96, vessels 384).</summary>
        public int AvoidanceRadius { get; }

        /// <inheritdoc />
        public bool Equals(MovementProfile other) => other != null && Id == other.Id && Domain == other.Domain && Layer == other.Layer
            && Height == other.Height && TurnRate == other.TurnRate && SpeedJitterPercent == other.SpeedJitterPercent
            && Accelerates == other.Accelerates && TurnSlowdownAngle == other.TurnSlowdownAngle
            && TurnSlowdownDivisor == other.TurnSlowdownDivisor && AccelerateNumerator == other.AccelerateNumerator
            && BrakeNumerator == other.BrakeNumerator && MinMovingSpeed == other.MinMovingSpeed && StopSpeed == other.StopSpeed
            && CatchUpPercent == other.CatchUpPercent && GroupPaceNumerator == other.GroupPaceNumerator
            && GroupPlaceSlack == other.GroupPlaceSlack && MaxHeightStep == other.MaxHeightStep && Equals(Slope, other.Slope)
            && Equals(Flight, other.Flight) && Equals(Body, other.Body) && Equals(Push, other.Push) && Avoidance == other.Avoidance
            && AvoidanceRadius == other.AvoidanceRadius;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as MovementProfile);

        /// <inheritdoc />
        public override int GetHashCode() => Id.GetHashCode() ^ (TurnRate << 4);
    }
}
