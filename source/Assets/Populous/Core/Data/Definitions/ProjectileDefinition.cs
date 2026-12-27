using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A projectile (plan F10.11): a shot that flies from its launch point to a target point or entity. Speed in world units per
    /// turn (0 = arrives the turn it is launched), heights in height units above the ground.
    /// </summary>
    public sealed class ProjectileDefinition : IEquatable<ProjectileDefinition>
    {
        /// <summary>A projectile.</summary>
        /// <exception cref="ArgumentException">Invalid id or a negative value.</exception>
        public ProjectileDefinition(string id, int speed, int startHeight, int aimHeight, int arc = 0, string cue = null, int aimPullBack = 0,
            ProjectileFlight flight = ProjectileFlight.Fireball, bool homing = false, string impact = null, string escort = null, int escortSpread = 0)
        {
            Id = DefinitionId.Require(id, "projectile");
            Speed = DefinitionId.NotNegative(speed, id, "speed");
            StartHeight = DefinitionId.NotNegative(startHeight, id, "startHeight");
            AimHeight = DefinitionId.NotNegative(aimHeight, id, "aimHeight");
            Arc = DefinitionId.NotNegative(arc, id, "arc");
            Cue = cue == null ? null : DefinitionId.Require(cue, "projectile \"" + id + "\" cue");
            AimPullBack = DefinitionId.NotNegative(aimPullBack, id, "aimPullBack");
            Flight = flight;
            Homing = homing;
            Impact = impact == null ? null : DefinitionId.Require(impact, "projectile \"" + id + "\" impact");
            Escort = escort == null ? null : DefinitionId.Require(escort, "projectile \"" + id + "\" escort");
            EscortSpread = DefinitionId.NotNegative(escortSpread, id, "escortSpread");
        }

        /// <summary>Stable id ("fireball", "bolt-of-light"…).</summary>
        public string Id { get; }

        /// <summary>World units per turn.</summary>
        public int Speed { get; }

        /// <summary>Height above the launcher where it starts.</summary>
        public int StartHeight { get; }

        /// <summary>Height above the target it aims at.</summary>
        public int AimHeight { get; }

        /// <summary>Extra height at mid-flight (0 = a straight line).</summary>
        public int Arc { get; }

        /// <summary>Cue of the shot while it flies, or null.</summary>
        public string Cue { get; }



        /// <summary>
        /// World units the shot's flight end is moved from the target back towards its start (0 = none). The impact still lands
        /// on the target; its effects get the flight's end as their origin (the lightning shot: 0x600, where the bolt's cloud
        /// hangs).
        /// </summary>
        public int AimPullBack { get; }

        /// <summary>How it flies (<see cref="ProjectileFlight"/>).</summary>
        public ProjectileFlight Flight { get; }

        /// <summary>
        /// Its aim follows the unit it was shot at, every turn (its place and altitude + <see cref="AimHeight"/>). A spell's
        /// shot follows its target only when the spell says so (<c>followTarget</c>).
        /// </summary>
        public bool Homing { get; }

        /// <summary>
        /// Effect spawned where a shot of it that carries no spell lands, when its shooter gives none (a person's shot: the
        /// firewarrior's blast), or null.
        /// </summary>
        public string Impact { get; }

        /// <summary>
        /// A projectile shot alongside it by a person, <see cref="EscortSpread"/> to the left while this one goes as far to the
        /// right; only the look: it lands nothing (the first of its two shots), or null.
        /// </summary>
        public string Escort { get; }

        /// <summary>How far to each side of the shooter the shot and its escort start, world units (0x60 = 96).</summary>
        public int EscortSpread { get; }

        /// <inheritdoc />
        public bool Equals(ProjectileDefinition other) =>
            other != null && Id == other.Id && Speed == other.Speed && StartHeight == other.StartHeight && AimHeight == other.AimHeight
            && Arc == other.Arc && Cue == other.Cue && AimPullBack == other.AimPullBack && Flight == other.Flight && Homing == other.Homing
            && Impact == other.Impact && Escort == other.Escort && EscortSpread == other.EscortSpread;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as ProjectileDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "projectile " + Id;
    }
}
