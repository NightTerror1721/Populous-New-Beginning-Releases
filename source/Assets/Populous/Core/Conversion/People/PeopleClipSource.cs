using System.Collections.Generic;
using Populous.Formats.Animations;

namespace Populous.Conversion.People
{
    /// <summary>One clip to import: where its frames come from and how it is drawn.</summary>
    public sealed class PeopleClipSource
    {
        public PeopleClipSource(string look, string clip, int animation, bool perTribeAnimation, int row, bool perTribeSheet)
        {
            Look = look;
            Clip = clip;
            Animation = animation;
            PerTribeAnimation = perTribeAnimation;
            Row = row;
            PerTribeSheet = perTribeSheet;
        }

        /// <summary>Our look id.</summary>
        public string Look { get; }

        /// <summary>Our clip name.</summary>
        public string Clip { get; }

        /// <summary>The animation (of tribe layer 0 for shamans).</summary>
        public int Animation { get; }

        /// <summary>Shamans: the animation is <see cref="Animation"/> + tribe layer.</summary>
        public bool PerTribeAnimation { get; }

        /// <summary>Draw-table row (13 … 23), or 0 for unclassified animations (drawn like row 14).</summary>
        public int Row { get; }

        /// <summary>Drawn in tribe colours (a shade mask is written); false for neutral looks (wild people).</summary>
        public bool PerTribeSheet { get; }

        /// <summary>One sheet per shaman design (1-8, plan F19.4.3): every clip of the shaman look.</summary>
        public bool PerDesign => PerTribeSheet && Look == OriginalPersonAnimations.ShamanLook;

        /// <summary>The animation entries that use this clip (empty for unclassified animations).</summary>
        public List<int> Entries { get; } = new List<int>();

        /// <summary>Variant elements drawn.</summary>
        public PersonVariant Variant => Row == 0 ? PersonVariant.Brave : OriginalPersonAnimations.VariantOfRow(Row);

        /// <summary>Game turns per frame.</summary>
        public int TurnsPerFrame => Row == 0 ? 1 : OriginalPersonAnimations.TurnsPerFrameOfRow(Row);

        /// <summary>Whether the clip loops.</summary>
        public bool Loops => Row == 0 || OriginalPersonAnimations.LoopsOfRow(Row);

        /// <summary>The animation drawn for a tribe layer.</summary>
        public int AnimationFor(int tribeLayer) => PerTribeAnimation && tribeLayer > 0 ? Animation + tribeLayer : Animation;

        /// <summary>Sheet path relative to <c>Assets/Populous</c>, with the design placeholder for per-design sheets.</summary>
        public string SheetPath => BasePath + ".png";

        /// <summary>Mask path relative to <c>Assets/Populous</c>, or null for neutral looks.</summary>
        public string MaskPath => PerTribeSheet ? BasePath + ShadeMaskFiles.Suffix : null;

        private string BasePath => "Art/People/" + Look + "/" + Clip
            + (PerDesign ? "_D" + Populous.Data.Appearance.PersonClipDefinition.DesignPlaceholder : string.Empty);
    }
}
