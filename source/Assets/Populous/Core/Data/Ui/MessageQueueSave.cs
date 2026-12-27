using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// The HUD message queue as saved with a match. Plain data: kinds by id (a mod's kind that is gone is dropped on load),
    /// places as raw world coordinates, ages and lifetimes in ticks of the saved match.
    /// </summary>
    public sealed class MessageQueueSave
    {
        /// <summary>The next serial to give.</summary>
        public int NextSerial = 1;

        /// <summary>The messages, oldest first.</summary>
        public readonly List<Entry> Messages = new List<Entry>();

        /// <summary>The fight-alert cooldown slots in use.</summary>
        public readonly List<CooldownEntry> Cooldowns = new List<CooldownEntry>();

        /// <summary>
        /// A watched all-AI match (plan F19.7 Q13): the tribe whose queue this document's own fields are (raw, 0 = a player's
        /// match, no others) …
        /// </summary>
        public int Watched;

        /// <summary>… and every other tribe's queue (their own <see cref="Tribes"/> empty).</summary>
        public readonly List<TribeQueue> Tribes = new List<TribeQueue>();

        /// <summary>One more tribe's queue.</summary>
        public sealed class TribeQueue
        {
            /// <summary>The tribe (raw 1–8).</summary>
            public int Tribe;

            /// <summary>Its queue.</summary>
            public MessageQueueSave Queue;
        }

        /// <summary>One message.</summary>
        public sealed class Entry
        {
            /// <summary>Serial.</summary>
            public int Serial;

            /// <summary>Kind id (<c>messages.json</c>).</summary>
            public string Kind = string.Empty;

            /// <summary>Flags (the kind's plus has-text / has-location).</summary>
            public int Flags;

            /// <summary>Zoomed to.</summary>
            public bool Zoomed;

            /// <summary>Age, ticks.</summary>
            public int Age;

            /// <summary>Lifetime, ticks (0 = until deleted).</summary>
            public int Lifetime;

            /// <summary>Original text id, −1 none.</summary>
            public int TextId = -1;

            /// <summary>Literal text, null none.</summary>
            public string Text;

            /// <summary>Raw place.</summary>
            public int X;

            /// <summary>Raw place.</summary>
            public int Z;

            /// <summary>True when the way back is set.</summary>
            public bool HasReturn;

            /// <summary>Raw way back.</summary>
            public int ReturnX;

            /// <summary>Raw way back.</summary>
            public int ReturnZ;

            /// <summary>Heading of the way back.</summary>
            public int ReturnAngle;

            /// <summary>Spell named, −1 none.</summary>
            public int Spell = -1;

            /// <summary>Colour tribe (raw, 0 neutral).</summary>
            public int Tribe;

            /// <summary>Rich-text arguments, null none.</summary>
            public string[] Args;
        }

        /// <summary>One cooldown slot.</summary>
        public sealed class CooldownEntry
        {
            /// <summary>Raw place.</summary>
            public int X;

            /// <summary>Raw place.</summary>
            public int Z;

            /// <summary>Ticks left.</summary>
            public int Left;
        }
    }
}
