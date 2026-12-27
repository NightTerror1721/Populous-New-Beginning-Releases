using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Input.Orders
{
    /// <summary>What kind of thing is under the pointer (plan F6.5). Later phases add buildings, scenery, vehicles…</summary>
    public enum PointerTargetKind : byte
    {
        /// <summary>The sky, or beyond the drawn disc.</summary>
        Nothing = 0,

        /// <summary>The landscape.</summary>
        Ground = 1,

        /// <summary>A person of the local tribe.</summary>
        OwnUnit = 2,

        /// <summary>A person of another tribe or a wild one.</summary>
        OtherUnit = 3,

        /// <summary>A tree or a wood pile.</summary>
        WoodSource = 4,

        /// <summary>An own plan or building under construction (plan F9.7: the original's ON_SHAPE / ON_BLDG_CONSTRUCTION).</summary>
        BuildSite = 5,

        /// <summary>An own finished building with a room (plan F9.9: the original's GO_IN context).</summary>
        Enterable = 6,

        /// <summary>A worship site (stone head, totem, obelisk, gargoyle, vault): the selection worships there (plan F10.7).</summary>
        WorshipSite = 7,

        /// <summary>An enemy person: the selection attacks it (plan F11.5; the original's ATTACK_TARGET 28).</summary>
        EnemyUnit = 8,

        /// <summary>An enemy building standing or going up: the selection attacks it (plan F11.5).</summary>
        EnemyBuilding = 9,

        /// <summary>A vehicle (plan F12.1.3): the selection boards it; without one, its riders are selected.</summary>
        Vehicle = 10,

        /// <summary>A guard post marker of the local player (the original's <c>ON_GUARD_POST</c>): the selection guards it.</summary>
        GuardPost = 11,
    }
}
