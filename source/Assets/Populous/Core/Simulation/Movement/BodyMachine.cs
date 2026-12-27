namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The only writer of <see cref="MoverState.Body"/>, <see cref="MoverState.BodyFlags"/> and
    /// <see cref="MoverState.BodySinceTick"/> (finding A). Transitions: <code> OnFeet / InHand / Carried / Tumbling / Airborne
    /// --KnockDown--> Tumbling or Airborne (MoverPush: every push of a person) Tumbling --TakeOff--> Airborne (PushPhysics:
    /// above the ground) Airborne --Land--> Tumbling (+Landed) (PushPhysics: down on the ground) Tumbling --Recover--> OnFeet
    /// (+Recovered unless KeepActivity) any --Carry--> Carried --EndCarry--> OnFeet (WhirlwindCarries) any --Grab--> InHand
    /// --LetGo--> OnFeet (HeldActivity) </code> <see cref="MoverState.BodySinceTick"/> changes when what the body is drawn as
    /// changes (on its feet, rolling, flying), so its clip restarts there.
    /// </summary>
    public static class BodyMachine
    {
        /// <summary>
        /// Knocks a person off its feet: in the air when <paramref name="aboveGround"/>. A landing not yet taken stays, so do a
        /// keep and a reset still to come; <see cref="BodyFlags.Fresh"/> only when it was on its feet until now (pushed again
        /// while off its feet, its half-steps go on).
        /// </summary>
        public static void KnockDown(ref MoverState m, bool aboveGround, bool keepActivity, long tick)
        {
            BodyState was = m.Body;
            BodyFlags wasFlags = m.BodyFlags;
            bool wasDown = HasLostControl(was);
            const BodyFlags kept = BodyFlags.Landed | BodyFlags.KeepActivity | BodyFlags.Recovered | BodyFlags.TwoStep;
            BodyFlags flags = (wasDown ? wasFlags & BodyFlags.Fresh : BodyFlags.Fresh) | (wasFlags & kept);
            if (keepActivity)
            {
                flags |= BodyFlags.KeepActivity;
            }

            if (aboveGround || was == BodyState.Airborne)
            {
                flags |= BodyFlags.FlyPose;
            }

            if (!wasDown || ((wasFlags ^ flags) & BodyFlags.FlyPose) != 0)
            {
                m.BodySinceTick = tick;
            }

            m.Body = aboveGround ? BodyState.Airborne : BodyState.Tumbling;
            m.BodyFlags = flags | BodyFlags.ExternalForce;
        }

        /// <summary>
        /// The start of a knocked-down mover's turn: a push since its last turn makes this a two-step turn (the push's step,
        /// then the lost-control step), else a one-step turn; the push mark is taken. Returns true for a two-step turn.
        /// </summary>
        public static bool StartTurn(ref MoverState m)
        {
            bool two = (m.BodyFlags & BodyFlags.ExternalForce) != 0;
            BodyFlags twoStep = two ? BodyFlags.TwoStep : BodyFlags.None;
            m.BodyFlags = (m.BodyFlags & ~(BodyFlags.ExternalForce | BodyFlags.TwoStep)) | twoStep;
            return two;
        }

        /// <summary>True when the current turn has the push's step (<see cref="StartTurn"/>).</summary>
        public static bool IsTwoStep(in MoverState m) => (m.BodyFlags & BodyFlags.TwoStep) != 0;

        /// <summary>A knocked-down person is above the ground at its half-step; its pose stays.</summary>
        public static void TakeOff(ref MoverState m)
        {
            if (m.Body == BodyState.Tumbling)
            {
                m.Body = BodyState.Airborne;
            }
        }

        /// <summary>An airborne person comes down at <paramref name="vy"/>: rolling, the landing signalled.</summary>
        public static void Land(ref MoverState m, short vy, long tick)
        {
            m.Body = BodyState.Tumbling;
            m.BodyFlags = (m.BodyFlags & ~BodyFlags.FlyPose) | BodyFlags.Landed;
            m.LandVy = vy;
            m.BodySinceTick = tick;
        }

        /// <summary>
        /// A knocked-down person gets control back: on its feet; it starts its default activity again
        /// (<see cref="BodyFlags.Recovered"/>) unless it keeps it. Returns true when it keeps its activity.
        /// </summary>
        public static bool Recover(ref MoverState m, long tick)
        {
            bool keep = (m.BodyFlags & BodyFlags.KeepActivity) != 0;
            m.Body = BodyState.OnFeet;
            BodyFlags recovered = keep ? BodyFlags.None : BodyFlags.Recovered;
            m.BodyFlags = (m.BodyFlags & BodyFlags.Landed) | recovered;
            m.BodySinceTick = tick;
            return keep;
        }

        /// <summary>
        /// The body becomes a soul where it is (in the original: the soul thing gets only the person's place, no velocity): on
        /// its feet, still, every mark gone. No-op for a body already on its feet.
        /// </summary>
        public static void Still(ref MoverState m, long tick)
        {
            if (m.Body == BodyState.OnFeet && m.BodyFlags == BodyFlags.None)
            {
                return;
            }

            m.Body = BodyState.OnFeet;
            m.BodyFlags = BodyFlags.None;
            m.BodySinceTick = tick;
            m.PushX = 0;
            m.PushY = 0;
            m.PushZ = 0;
            m.Spin = 0;
        }

        /// <summary>A whirlwind takes the person (state 24): every mark goes.</summary>
        public static void Carry(ref MoverState m, long tick)
        {
            m.Body = BodyState.Carried;
            m.BodyFlags = BodyFlags.None;
            m.BodySinceTick = tick;
        }

        /// <summary>The whirlwind lets the person go (thrown: already knocked down; else on its feet where it is).</summary>
        public static void EndCarry(ref MoverState m)
        {
            if (m.Body == BodyState.Carried)
            {
                m.Body = BodyState.OnFeet;
            }
        }

        /// <summary>A flying hunter takes the person in its hand (state 40): no push, no ground, every mark goes.</summary>
        public static void Grab(ref MoverState m, long tick)
        {
            if ((m.Body != BodyState.OnFeet && m.Body != BodyState.InHand) || m.BodyFlags != BodyFlags.None)
            {
                m.BodySinceTick = tick;
            }

            m.Body = BodyState.InHand;
            m.BodyFlags = BodyFlags.None;
        }

        /// <summary>Out of the hunter's hand without a throw (the hold ended): on its feet where it is.</summary>
        public static void LetGo(ref MoverState m)
        {
            if (m.Body == BodyState.InHand)
            {
                m.Body = BodyState.OnFeet;
            }
        }

        /// <summary>The ground under a standing mover changed: settle it on its next tick (<see cref="MoverGround"/>).</summary>
        public static void MarkSettle(ref MoverState m)
        {
            if (m.Body == BodyState.OnFeet)
            {
                m.BodyFlags |= BodyFlags.Settle;
            }
        }

        /// <summary>True (and the mark cleared) when the mover was marked to settle.</summary>
        public static bool TakeSettle(ref MoverState m) => Take(ref m, BodyFlags.Settle);

        /// <summary>True (and the signal cleared) when it came down since the last call: its vertical speed is in <see cref="MoverState.LandVy"/>.</summary>
        public static bool TakeLanding(ref MoverState m) => Take(ref m, BodyFlags.Landed);

        /// <summary>True (and the signal cleared) when it got control back and must start its default activity again.</summary>
        public static bool TakeRecovered(ref MoverState m) => Take(ref m, BodyFlags.Recovered);

        /// <summary>Knocked down from its feet and waiting for its next turn to move (<see cref="BodyFlags.Fresh"/>).</summary>
        public static bool IsFresh(in MoverState m) => (m.BodyFlags & BodyFlags.Fresh) != 0;

        /// <summary>Its turn has come: it moves from this tick on.</summary>
        public static void EndFresh(ref MoverState m) => m.BodyFlags &= ~BodyFlags.Fresh;

        /// <summary>True for the states a push moves (rolling or flying).</summary>
        public static bool HasLostControl(BodyState body) => body == BodyState.Tumbling || body == BodyState.Airborne;

        private static bool Take(ref MoverState m, BodyFlags flag)
        {
            if ((m.BodyFlags & flag) == 0)
            {
                return false;
            }

            m.BodyFlags &= ~flag;
            return true;
        }
    }
}
