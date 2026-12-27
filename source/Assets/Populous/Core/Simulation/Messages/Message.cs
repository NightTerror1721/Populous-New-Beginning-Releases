using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Ui;

namespace Populous.Simulation.Messages
{
    /// <summary>
    /// One HUD message (0x2d bytes): its kind, flags, age and lifetime in world updates, text, place, the camera to return to
    /// after a zoom, the spell it names and the tribe whose colour fills it.
    /// </summary>
    public struct Message
    {
        /// <summary>Unique number, for scripts and the view.</summary>
        public int Serial;

        /// <summary>Kind index in <see cref="MessageKinds"/>.</summary>
        public int Kind;

        /// <summary>The kind's flags plus <see cref="MessageFlags.HasText"/> /
        /// <see cref="MessageFlags.HasLocation"/>.</summary>
        public MessageFlags Flags;

        /// <summary>Zoomed to (0x200000): a right click returns; leaving the place deletes it.</summary>
        public bool Zoomed;

        /// <summary>World updates since it was made (+0).</summary>
        public int Age;

        /// <summary>World updates it lives, 0 = until deleted.</summary>
        public int Lifetime;

        /// <summary>Text id of the original table, −1 none.</summary>
        public int TextId;

        /// <summary>A literal text (scripts, mods), null none; wins over <see cref="TextId"/>.</summary>
        public string Text;

        /// <summary>The values of the text's <c>&lt;var=…&gt;</c> tags (scripts; rich text F13.11.6), null none.</summary>
        public string[] Args;

        /// <summary>The place, when <see cref="MessageFlags.HasLocation"/>.</summary>
        public WorldCoord Location;

        /// <summary>The camera's place before the zoom.</summary>
        public WorldCoord ReturnCamera;

        /// <summary>The camera's heading before the zoom, 0 … 2047.</summary>
        public int ReturnAngle;

        /// <summary>True when <see cref="ReturnCamera"/> holds a place (the camera at creation, or before the first zoom).</summary>
        public bool HasReturn;

        /// <summary>The spell it names (the spell alert's icon), −1 none.</summary>
        public int Spell;

        /// <summary>The tribe whose colour fills the icon, neutral none.</summary>
        public TribeId Tribe;

        /// <summary>True when it carries a place.</summary>
        public readonly bool HasLocation => (Flags & MessageFlags.HasLocation) != 0;

        /// <summary>True when it carries a text.</summary>
        public readonly bool HasText => (Flags & MessageFlags.HasText) != 0;
    }
}
