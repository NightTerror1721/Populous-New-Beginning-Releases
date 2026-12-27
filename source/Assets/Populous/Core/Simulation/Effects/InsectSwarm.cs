using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Hazards;

namespace Populous.Simulation.Effects
{
    /// <summary>One insect plague's flies (<see cref="InsectSwarms"/>). Positions in world units, altitude absolute.</summary>
    public sealed class InsectSwarm
    {
        internal InsectSwarm(EntityId effect, int flies)
        {
            Effect = effect;
            X = new int[flies];
            Z = new int[flies];
            Y = new int[flies];
            Vx = new int[flies];
            Vz = new int[flies];
            Hover = new int[flies];
            State = new byte[flies];
            Hidden = new bool[flies];
            OwnerColour = new bool[flies];
            DotX = new int[flies * InsectSwarms.DotsPerFly];
            DotZ = new int[flies * InsectSwarms.DotsPerFly];
            Carrier = new EntityId[flies];
            CarryStep = new int[flies];
            CarryLift = new SpiralLift[flies];
        }

        /// <summary>The plague effect.</summary>
        public EntityId Effect { get; private set; }

        /// <summary>Flies.</summary>
        public int Count => X.Length;

        /// <summary>True once the flies were made (the plague's first turn).</summary>
        public bool Spawned { get; internal set; }

        internal int[] X;
        internal int[] Z;
        internal int[] Y;
        internal int[] Vx;
        internal int[] Vz;
        internal int[] Hover;
        internal byte[] State;
        internal bool[] Hidden;
        internal bool[] OwnerColour;
        internal int[] DotX;
        internal int[] DotZ;

        /// <summary>What carries a fly round its spiral, or none.</summary>
        internal EntityId[] Carrier;

        /// <summary>The spiral point a carried fly is on next (the original's spiral state − 3).</summary>
        internal int[] CarryStep;

        /// <summary>The spiral of a carried fly.</summary>
        internal SpiralLift[] CarryLift;

        /// <summary>True when fly <paramref name="f"/> goes round a carrier's spiral.</summary>
        public bool IsCarried(int f) => !Carrier[f].IsNone;

        /// <summary>Fly position x (units).</summary>
        public ReadOnlySpan<int> PositionsX => X;

        /// <summary>Fly position z (units).</summary>
        public ReadOnlySpan<int> PositionsZ => Z;

        /// <summary>Fly altitude.</summary>
        public ReadOnlySpan<int> Altitudes => Y;

        /// <summary>Dot offsets x of every fly (<see cref="InsectSwarms.DotsPerFly"/> each; dot 0 is the fly, offset 0).</summary>
        public ReadOnlySpan<int> DotsX => DotX;

        /// <summary>Dot offsets z.</summary>
        public ReadOnlySpan<int> DotsZ => DotZ;

        /// <summary>True for a fly not drawn: inside a building or gone over the plague's last turns.</summary>
        public ReadOnlySpan<bool> Inside => Hidden;

        /// <summary>True for a fly in its owner's colour (1 in 4; the original 1 in 16); the others are dark.</summary>
        public ReadOnlySpan<bool> InOwnerColour => OwnerColour;

        /// <summary>Whether every fly is inside.</summary>
        internal bool AllInside()
        {
            for (int f = 0; f < Hidden.Length; f++)
            {
                if (!Hidden[f] && State[f] != Gone)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The state of a fly hovering round its plague.</summary>
        internal const byte Hovering = 0;

        /// <summary>The state of a fly going to the building's door.</summary>
        internal const byte GoingIn = 1;

        /// <summary>The state of a fly going from the door to the building's inside point.</summary>
        internal const byte Entering = 2;

        /// <summary>The state of a fly coming back out to the door.</summary>
        internal const byte Leaving = 3;

        /// <summary>The state of a fly gone over the plague's last turns.</summary>
        internal const byte Gone = 255;

        /// <summary>Where the flies go in and out: the door of the building visited (units).</summary>
        internal int DoorX;

        /// <summary>See <see cref="DoorX"/>.</summary>
        internal int DoorZ;

        /// <summary>Where the flies hide in the building visited (its inside point, units).</summary>
        internal int InsideX;

        /// <summary>See <see cref="InsideX"/>.</summary>
        internal int InsideZ;

        /// <summary>
        /// Every fly not gone takes <paramref name="state"/>, one on a carrier's spiral too.
        /// </summary>
        internal void SendAll(byte state)
        {
            for (int f = 0; f < State.Length; f++)
            {
                if (State[f] != Gone)
                {
                    State[f] = state;
                    Carrier[f] = EntityId.None;
                }
            }
        }

        /// <summary>Whether no fly is inside.</summary>
        internal bool NoneInside()
        {
            for (int f = 0; f < Hidden.Length; f++)
            {
                if (Hidden[f] && State[f] != Gone)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Makes this swarm as new for <paramref name="effect"/> (its fly count stays): every array cleared and every field back to
        /// its default, as the constructor leaves them, so a pooled swarm and a new one play the same.
        /// </summary>
        internal void Reset(EntityId effect)
        {
            Effect = effect;
            Spawned = false;
            Array.Clear(X, 0, X.Length);
            Array.Clear(Z, 0, Z.Length);
            Array.Clear(Y, 0, Y.Length);
            Array.Clear(Vx, 0, Vx.Length);
            Array.Clear(Vz, 0, Vz.Length);
            Array.Clear(Hover, 0, Hover.Length);
            Array.Clear(State, 0, State.Length);
            Array.Clear(Hidden, 0, Hidden.Length);
            Array.Clear(OwnerColour, 0, OwnerColour.Length);
            Array.Clear(DotX, 0, DotX.Length);
            Array.Clear(DotZ, 0, DotZ.Length);
            Array.Clear(Carrier, 0, Carrier.Length);
            Array.Clear(CarryStep, 0, CarryStep.Length);
            Array.Clear(CarryLift, 0, CarryLift.Length);
            DoorX = 0;
            DoorZ = 0;
            InsideX = 0;
            InsideZ = 0;
        }

        internal void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Effect.Raw);
            hasher.Add(Spawned);
            hasher.Add(X);
            hasher.Add(Z);
            hasher.Add(Y);
            hasher.Add(Vx);
            hasher.Add(Vz);
            hasher.Add(Hover);
            hasher.Add(State);
            hasher.Add(DotX);
            hasher.Add(DotZ);
            hasher.Add(DoorX);
            hasher.Add(DoorZ);
            hasher.Add(InsideX);
            hasher.Add(InsideZ);
            for (int f = 0; f < Carrier.Length; f++)
            {
                hasher.Add(Carrier[f].Raw);
                if (!Carrier[f].IsNone)
                {
                    hasher.Add(CarryStep[f]);
                    CarryLift[f].AppendTo(ref hasher);
                }
            }
            foreach (bool h in Hidden)
            {
                hasher.Add(h);
            }

            foreach (bool o in OwnerColour)
            {
                hasher.Add(o);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: Effect
            writer.Add(Spawned);
            writer.AddArray(X);
            writer.AddArray(Z);
            writer.AddArray(Y);
            writer.AddArray(Vx);
            writer.AddArray(Vz);
            writer.AddArray(Hover);
            writer.AddArray(State);
            writer.AddArray(Hidden);
            writer.AddArray(OwnerColour);
            writer.AddArray(DotX);
            writer.AddArray(DotZ);
            writer.AddArray(Carrier);
            writer.AddArray(CarryStep);
            writer.Add(CarryLift.Length);
            for (int i = 0; i < CarryLift.Length; i++)
            {
                CarryLift[i].WriteState(writer);
            }

            writer.Add(DoorX);
            writer.Add(DoorZ);
            writer.Add(InsideX);
            writer.Add(InsideZ);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Spawned = reader.ReadBool();
            reader.ReadArray(ref X, 1 << 24);
            reader.ReadArray(ref Z, 1 << 24);
            reader.ReadArray(ref Y, 1 << 24);
            reader.ReadArray(ref Vx, 1 << 24);
            reader.ReadArray(ref Vz, 1 << 24);
            reader.ReadArray(ref Hover, 1 << 24);
            reader.ReadArray(ref State, 1 << 24);
            reader.ReadArray(ref Hidden, 1 << 24);
            reader.ReadArray(ref OwnerColour, 1 << 24);
            reader.ReadArray(ref DotX, 1 << 24);
            reader.ReadArray(ref DotZ, 1 << 24);
            reader.ReadArray(ref Carrier, 1 << 24);
            reader.ReadArray(ref CarryStep, 1 << 24);
            int CarryLiftCount = reader.ReadCount(1 << 24);
            if (CarryLift.Length != CarryLiftCount)
            {
                CarryLift = new SpiralLift[CarryLiftCount];
            }

            for (int i = 0; i < CarryLift.Length; i++)
            {
                CarryLift[i].ReadState(reader);
            }

            DoorX = reader.ReadInt();
            DoorZ = reader.ReadInt();
            InsideX = reader.ReadInt();
            InsideZ = reader.ReadInt();
        }
    }
}
