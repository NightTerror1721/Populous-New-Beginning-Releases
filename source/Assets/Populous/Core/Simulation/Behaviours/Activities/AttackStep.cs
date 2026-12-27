namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>The steps of <see cref="AttackActivity"/> (the original attack sub-steps).</summary>
    public enum AttackStep : byte
    {
        /// <summary>Find a target (the order's own, or the pick in the area); none left ends the order.</summary>
        Search = 0,

        /// <summary>Walk to the target person and start or join its fight (0x22 / 0x26).</summary>
        GoToUnit = 1,

        /// <summary>The target's fight is full: wait near it, watching, and join when there is room (0x28).</summary>
        WaitWatching = 2,

        /// <summary>Walk to the target building's door (0x1e).</summary>
        GoToEntrance = 3,

        /// <summary>
        /// Inside the building at a point round its spawn point (or on it, the shaman), hammering: under attack and hit every
        /// turn for 8 + 0 … 15 turns, then to another point (0x2e).
        /// </summary>
        DamageBuilding = 4,

        /// <summary>A ranged attacker walks until its target is in sight, then waits there, facing it, for its recharge (F11.7).</summary>
        Ranged = 5,

        /// <summary>Stopped and facing the target, it plays its shooting clip; at its end the volley leaves (0x2c, F11.7).</summary>
        Fire = 6,

        /// <summary>A prison's attacker walks to a point round it (0x34, plan F11.12: <see cref="Combat.Prison.AttackPoint"/>).</summary>
        GoRoundPrison = 7,

        /// <summary>… and hits it every turn from there, keeping it under attack (0x35).</summary>
        HitPrison = 8,

        /// <summary>From the door, straight into the building to its spawn point; 64 turns at most (0x1f).</summary>
        EnterBuilding = 9,

        /// <summary>On the spawn point with occupants inside: the building shakes; every 16 turns one is pulled out into a fight (0x25).</summary>
        Rummage = 10,

        /// <summary>Straight to a random point at the type's work radius round the spawn point (the shaman: the spawn point; 0x17).</summary>
        GoRoundBuilding = 11,
    }
}
