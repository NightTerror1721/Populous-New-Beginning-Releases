using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Pieces;
using Populous.Simulation.Saving;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Projectiles
{
    /// <summary>A shot in flight (plan F10.11).</summary>
    public struct ProjectileData
    {
        /// <summary>Unique id of the shot (in launch order).</summary>
        public int Id;

        /// <summary>Projectile definition index.</summary>
        public int Definition;

        /// <summary>Spell whose impact it carries, or −1.</summary>
        public int Spell;

        /// <summary>Owner.</summary>
        public TribeId Owner;

        /// <summary>Where it is.</summary>
        public WorldCoord Position;

        /// <summary>Its altitude.</summary>
        public int Altitude;

        /// <summary>Where it was launched (the view slides its first turn from there: a close shot arrives on the turn it is launched).</summary>
        public WorldCoord LaunchPosition;

        /// <summary>The altitude it was launched at.</summary>
        public int LaunchAltitude;

        /// <summary>Where it flies to.</summary>
        public WorldCoord Target;

        /// <summary>The altitude it aims at.</summary>
        public int TargetAltitude;

        /// <summary>Entity it aims at (the spell's target), or none.</summary>
        public EntityId TargetEntity;

        /// <summary>Where the cast came from (the caster's side of directional spells).</summary>
        public WorldCoord Origin;

        /// <summary>Where the impact lands: the target, which the flight's end (<see cref="Target"/>) differs from for a pulled-back shot.</summary>
        public WorldCoord ImpactPoint;

        /// <summary>World units per turn.</summary>
        public int Speed;

        /// <summary>Turns flown.</summary>
        public int Turns;

        /// <summary>Times it rebounded already (a shot rebounds once).</summary>
        public byte Rebounds;

        /// <summary>It reached its target last turn: it stays there one turn more, then goes.</summary>
        public bool Arrived;

        /// <summary>Effect spawned where a shot without spell lands (the firestorm's fireballs), or −1.</summary>
        public int ImpactEffect;

        /// <summary>Who shot it (a person's shot), or none: its impact's source (kill credit, the push's side, return fire).</summary>
        public EntityId Source;

        /// <summary>Values handed to <see cref="ImpactEffect"/> (a person's shot).</summary>
        public ShotArgs ImpactArgs;

        /// <summary>A lobbed shot's step along x a turn (world units; 0 for an aimed shot).</summary>
        public int VelocityX;

        /// <summary>A lobbed shot's step along z a turn.</summary>
        public int VelocityZ;

        /// <summary>A lobbed shot's climb a turn (height units; it falls once negative).</summary>
        public int VelocityY;

        /// <summary>What a lobbed shot's climb loses each turn; 0 for an aimed shot (which flies to its target).</summary>
        public int Gravity;

        /// <summary>True for a lobbed shot (<see cref="ProjectileStore.Lob"/>).</summary>
        public bool IsLobbed => Gravity > 0;

        /// <summary>Adds the shot to a hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Id);
            hasher.Add(Definition | (Spell << 16));
            hasher.Add((uint)Owner.Raw | ((uint)Rebounds << 8) | ((uint)IntMath.Bit(Arrived) << 16));
            hasher.Add(Position.RawX);
            hasher.Add(Position.RawZ);
            hasher.Add(Altitude);
            hasher.Add(Target.RawX);
            hasher.Add(Target.RawZ);
            hasher.Add(TargetAltitude);
            hasher.Add(TargetEntity.Raw);
            hasher.Add(Origin.RawX);
            hasher.Add(Origin.RawZ);
            hasher.Add(ImpactPoint.RawX);
            hasher.Add(ImpactPoint.RawZ);
            hasher.Add(Speed);
            hasher.Add(Turns);
            hasher.Add(ImpactEffect);
            hasher.Add(VelocityX);
            hasher.Add(VelocityZ);
            hasher.Add(VelocityY);
            hasher.Add(Gravity);
            hasher.Add(LaunchPosition.RawX);
            hasher.Add(LaunchPosition.RawZ);
            hasher.Add(LaunchAltitude);
            if (!Source.IsNone || ImpactArgs.Given != 0)
            {
                hasher.Add(Source.Raw);
                hasher.Add(ImpactArgs.Given);
                hasher.Add(ImpactArgs.A);
                hasher.Add(ImpactArgs.B);
                hasher.Add(ImpactArgs.C);
                hasher.Add(ImpactArgs.D);
            }
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Id);
            writer.Add(Definition);
            writer.Add(Spell);
            writer.Add(Owner);
            writer.Add(Position);
            writer.Add(Altitude);
            writer.Add(LaunchPosition);
            writer.Add(LaunchAltitude);
            writer.Add(Target);
            writer.Add(TargetAltitude);
            writer.Add(TargetEntity);
            writer.Add(Origin);
            writer.Add(ImpactPoint);
            writer.Add(Speed);
            writer.Add(Turns);
            writer.Add(Rebounds);
            writer.Add(Arrived);
            writer.Add(ImpactEffect);
            writer.Add(Source);
            writer.Add(ImpactArgs);
            writer.Add(VelocityX);
            writer.Add(VelocityZ);
            writer.Add(VelocityY);
            writer.Add(Gravity);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Id = reader.ReadInt();
            Definition = reader.ReadInt();
            Spell = reader.ReadInt();
            Owner = reader.ReadTribeId();
            Position = reader.ReadWorldCoord();
            Altitude = reader.ReadInt();
            LaunchPosition = reader.ReadWorldCoord();
            LaunchAltitude = reader.ReadInt();
            Target = reader.ReadWorldCoord();
            TargetAltitude = reader.ReadInt();
            TargetEntity = reader.ReadEntityId();
            Origin = reader.ReadWorldCoord();
            ImpactPoint = reader.ReadWorldCoord();
            Speed = reader.ReadInt();
            Turns = reader.ReadInt();
            Rebounds = reader.ReadByte();
            Arrived = reader.ReadBool();
            ImpactEffect = reader.ReadInt();
            Source = reader.ReadEntityId();
            ImpactArgs = reader.ReadShotArgs();
            VelocityX = reader.ReadInt();
            VelocityZ = reader.ReadInt();
            VelocityY = reader.ReadInt();
            Gravity = reader.ReadInt();
        }
    }
}
