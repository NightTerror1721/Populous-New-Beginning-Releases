using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A kind of unit. Times and speeds are in the time units of the owning <see cref="GameDefinitions.TimeBase"/>.
    /// The first version carries what <c>constant.dat</c> gives; later phases add fields with a new format version.
    /// </summary>
    public sealed class UnitDefinition : IEquatable<UnitDefinition>
    {
        /// <summary>A unit definition.</summary>
        /// <exception cref="ArgumentException">Invalid id or a negative value.</exception>
        public UnitDefinition(string id, UnitRole role, int life, int speed, int manaPerUpdate, int meleeDamage, bool selectable = true,
            string movement = null, string arrival = null, string idleActivity = null, int? woodCarry = null, int? chopTurns = null,
            UnitBody body = null, int? populationWeight = null, UnitCombat combat = null)
        {
            Body = body;
            Selectable = selectable;
            Id = DefinitionId.Require(id, "unit");
            Role = role;
            Life = DefinitionId.NotNegative(life, id, "life");
            Speed = DefinitionId.NotNegative(speed, id, "speed");
            ManaPerUpdate = DefinitionId.NotNegative(manaPerUpdate, id, "manaPerUpdate");
            Combat = combat ?? UnitCombat.ForRole(role, DefinitionId.NotNegative(meleeDamage, id, "meleeDamage"));
            Movement = string.IsNullOrEmpty(movement) ? MovementDefaults.ProfileFor(Id, role) : DefinitionId.Require(movement, "movement profile");
            Arrival = string.IsNullOrEmpty(arrival) ? ArrivalNames.ForRole(role, Movement) : ArrivalNames.Parse(arrival);
            IdleActivity = string.IsNullOrEmpty(idleActivity) ? IdleActivityFor(role) : DefinitionId.Require(idleActivity, "idle activity");
            WoodCarry = DefinitionId.NotNegative(woodCarry ?? (role == UnitRole.Brave ? 1 : 0), id, "woodCarry");
            ChopTurns = DefinitionId.NotNegative(chopTurns ?? (role == UnitRole.AngelOfDeath ? 0 : 20), id, "chopTurns");
            PopulationWeight = DefinitionId.NotNegative(populationWeight ?? PopulationWeightFor(role), id, "populationWeight");
        }

        /// <summary>
        /// What one unit adds to its tribe's growth count, the number the housing cap and the growth bands read (in the
        /// original: brave, warrior, preacher, spy and firewarrior × their <c>CONV_*</c>, all 1 in constant.dat; the shaman,
        /// wild people and angels add nothing). A mod can make specialists heavier.
        /// </summary>
        public int PopulationWeight { get; }

        /// <summary>The original's weight per role: 1 for the five follower roles, 0 for the rest.</summary>
        public static int PopulationWeightFor(UnitRole role) => role <= UnitRole.Firewarrior ? 1 : 0;

        /// <summary>The 3D body it is drawn as, where the simulation needs its numbers (the Angel of Death's hand point and faces), or null.</summary>
        public UnitBody Body { get; }

        /// <summary>Wood units carried per trip; 0 = cannot gather (Krampus: braves 1).</summary>
        public int WoodCarry { get; }

        /// <summary>Turns to chop a load from a tree.</summary>
        public int ChopTurns { get; }

        /// <summary>
        /// What the unit does with no order (plan F8, D3): an activity name ("wait", "wild-roam", "none"…), checked when a
        /// match is built. From the role when the file has none.
        /// </summary>
        public string IdleActivity { get; }

        /// <summary>
        /// The original's default state per type: wild people roam, the Angel of Death hunts (ANGEL_ROAM, at once), everyone
        /// else waits.
        /// </summary>
        public static string IdleActivityFor(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Wild:
                    return "wild-roam";
                case UnitRole.AngelOfDeath:
                    return "flying-hunter";
                default:
                    return "wait";
            }
        }

        /// <summary>How the unit arrives (plan F7.11; from the role when the file has none).</summary>
        public ArrivalRule Arrival { get; }

        /// <summary>Movement profile id (plan F7; from the role when the file has none).</summary>
        public string Movement { get; }

        /// <summary>Stable id ("brave", "warrior"…).</summary>
        public string Id { get; }

        /// <summary>Behaviour family.</summary>
        public UnitRole Role { get; }

        /// <summary>Health points at full life.</summary>
        public int Life { get; }

        /// <summary>World units moved per time unit.</summary>
        public int Speed { get; }

        /// <summary>Mana the unit gives its tribe at each mana update.</summary>
        public int ManaPerUpdate { get; }

        /// <summary>Damage of one melee blow; 0 when it does not fight in melee (the <c>combat</c> object's <c>meleeDamage</c>).</summary>
        public int MeleeDamage => Combat.MeleeDamage;

        /// <summary>
        /// Its combat numbers (plan F11.2): melee, auto-guard, fight moves, training cost, shots. From the role's original values
        /// when the file has none (with <c>meleeDamage</c> as the blow); a given object wins over the <c>meleeDamage</c> argument.
        /// </summary>
        public UnitCombat Combat { get; }

        /// <summary>Whether its owner can select it (plan F6, D4); false for units no player commands, like the Angel of Death.</summary>
        public bool Selectable { get; }

        /// <inheritdoc />
        public bool Equals(UnitDefinition other) =>
            other != null && Id == other.Id && Role == other.Role && Life == other.Life && Speed == other.Speed
            && ManaPerUpdate == other.ManaPerUpdate && Selectable == other.Selectable
            && Movement == other.Movement && Arrival == other.Arrival && IdleActivity == other.IdleActivity && WoodCarry == other.WoodCarry
            && ChopTurns == other.ChopTurns && PopulationWeight == other.PopulationWeight && Equals(Body, other.Body)
            && Combat.Equals((object)other.Combat);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as UnitDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "unit " + Id;
    }
}
