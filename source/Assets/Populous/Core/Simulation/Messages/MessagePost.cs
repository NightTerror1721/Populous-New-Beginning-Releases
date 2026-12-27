using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Messages
{
    /// <summary>What to post (<see cref="MessageQueue.Post"/>).</summary>
    public struct MessagePost
    {
        /// <summary>Text id, −1 none.</summary>
        public int TextId;

        /// <summary>Literal text, null none.</summary>
        public string Text;

        /// <summary>The values of the text's <c>&lt;var=…&gt;</c> tags (by index, or <c>name=value</c>), null none.</summary>
        public string[] Args;

        /// <summary>The place, null none.</summary>
        public WorldCoord? Location;

        /// <summary>The camera when posted (the return point after a zoom), null unknown.</summary>
        public WorldCoord? Camera;

        /// <summary>The camera heading when posted, 0 … 2047.</summary>
        public int CameraAngle;

        /// <summary>The spell named, −1 none.</summary>
        public int Spell;

        /// <summary>Colour tribe.</summary>
        public TribeId Tribe;

        /// <summary>Lifetime in game turns (12/s); null = the kind's (a <c>perSpell</c> kind needs one).</summary>
        public int? Lifetime;

        /// <summary>A post with nothing set.</summary>
        public static MessagePost Empty => new MessagePost { TextId = -1, Spell = -1 };
    }
}
