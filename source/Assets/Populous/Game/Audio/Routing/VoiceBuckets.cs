using Populous.Data.Definitions;

namespace Populous.Audio.Routing
{
    /// <summary>
    /// The people of a selection or an order, counted the way the original's voices count them (plan F14.5): the shaman, spies,
    /// preachers and the others (braves, warriors, firewarriors).
    /// </summary>
    public struct VoiceBuckets
    {
        /// <summary>The shaman is among them.</summary>
        public bool Shaman;

        /// <summary>Spies.</summary>
        public int Spies;

        /// <summary>Preachers.</summary>
        public int Preachers;

        /// <summary>Everyone else.</summary>
        public int Others;

        /// <summary>Counts one person of <paramref name="role"/>.</summary>
        public void Add(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Shaman:
                    Shaman = true;
                    break;
                case UnitRole.Spy:
                    Spies++;
                    break;
                case UnitRole.Preacher:
                    Preachers++;
                    break;
                default:
                    Others++;
                    break;
            }
        }

        /// <summary>The key of a count: "1", "2", "3" or "4" (4 or more), null for none.</summary>
        public static string CountKey(int count) => count <= 0 ? null : count == 1 ? "1" : count == 2 ? "2" : count == 3 ? "3" : "4";

        /// <summary>The single-person key of <paramref name="role"/>.</summary>
        public static string SingleKey(UnitRole role) =>
            role == UnitRole.Preacher ? "preacher1" : role == UnitRole.Spy ? "spy1" : role == UnitRole.Shaman ? "shaman" : "other1";
    }
}
