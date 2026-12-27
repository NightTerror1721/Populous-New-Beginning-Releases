namespace Populous.Formats.Models
{
    /// <summary>
    /// Which object records of a bank draw each building definition (0x40 per owner): <see cref="Rule.Shared"/> one record for
    /// every owner; <see cref="Rule.PerOwner"/> record + owner layer (0 … 3); <see cref="Rule.Hut"/> a base of
    /// <see cref="HutBases"/> picked per thing (the look's choice), + size + 3 · owner layer. Layers 4-7 are the new building
    /// styles 5-8, records from <see cref="StyleRecordBase"/> (<see cref="BuildingStyleModels"/>). The one table the model
    /// import and the building faces import share. The wall is drawn by another renderer and the gate's record is empty, so
    /// neither is here.
    /// </summary>
    public static class OriginalBuildingModels
    {
        /// <summary>How a building's record follows its owner.</summary>
        public enum Rule
        {
            /// <summary>One record for every owner.</summary>
            Shared,

            /// <summary>Record + owner layer.</summary>
            PerOwner,

            /// <summary>Hut base (the look's choice) + size + 3 · owner layer.</summary>
            Hut,
        }

        /// <summary>Owner layers of a per-owner or hut building: the original's four and the new styles 5-8 (layers 4-7).</summary>
        public const int OwnerLayers = 8;

        /// <summary>The original's owner layers (0-3), each a record of its own bank.</summary>
        public const int OriginalLayers = 4;

        /// <summary>
        /// First record of the new building styles (<see cref="BuildingStyleModels"/>): layer l (4-7) of the building whose
        /// layer-0 record is r is record <c>StyleRecordBase + 4 · r + (l − 4)</c>.
        /// </summary>
        public const int StyleRecordBase = 256;

        /// <summary>The definition whose new styles are models of their own (the four original spy huts differ too).</summary>
        public const string RedesignedDefinition = "spy-training";

        /// <summary>Building definition → first record (the size for a hut) and its rule.</summary>
        public static readonly (string Definition, int Record, Rule Rule)[] Rows =
        {
            ("hut", 0, Rule.Hut), ("hut-2", 1, Rule.Hut), ("hut-3", 2, Rule.Hut),
            ("tower", 79, Rule.PerOwner), ("temple", 95, Rule.PerOwner), ("spy-training", 91, Rule.PerOwner),
            ("warrior-training", 103, Rule.PerOwner), ("firewarrior-training", 99, Rule.PerOwner),
            ("boathouse", 83, Rule.PerOwner), ("boathouse-2", 83, Rule.PerOwner),
            ("balloon-hut", 87, Rule.PerOwner), ("balloon-hut-2", 87, Rule.PerOwner),
            ("guard-post", 7, Rule.Shared), ("vault-of-knowledge", 152, Rule.Shared), ("prison", 156, Rule.Shared),
        };

        /// <summary>The three hut shapes the original picks from (the hut look's choices, in order).</summary>
        public static readonly int[] HutBases = { 107, 119, 131 };

        /// <summary>The record of a row for look choice <paramref name="look"/> and owner layer <paramref name="layer"/>.</summary>
        public static int RecordOf(int record, Rule rule, int look, int layer)
        {
            layer &= OwnerLayers - 1;
            if (rule != Rule.Shared && layer >= OriginalLayers)
            {
                return StyleRecord(RecordOf(record, rule, look, 0), layer);
            }

            switch (rule)
            {
                case Rule.PerOwner:
                    return record + layer;
                case Rule.Hut:
                    return HutBases[(int)((uint)look % (uint)HutBases.Length)] + record + (3 * layer);
                default:
                    return record;
            }
        }

        /// <summary>The record of new style layer <paramref name="layer"/> (4-7) of the building whose layer-0 record is <paramref name="layer0Record"/>.</summary>
        public static int StyleRecord(int layer0Record, int layer) => StyleRecordBase + (4 * layer0Record) + ((layer - OriginalLayers) & 3);

        // The drum tower's source layer for styles 5-8.
        private static readonly int[] TowerSourceLayers = { 3, 0, 1, 2 };

        /// <summary>
        /// The original layer whose points (and <c>smoke.txt</c> offsets) a new style's record of layer-0 record
        /// <paramref name="layer0Record"/> was made from: the drum tower of styles 5-8 from layers 3, 0, 1, 2; the temple and the
        /// large hut of the second shape (whose layers order their points differently) from layer 3; −1 when the record's points
        /// average the four layers (then so do its offsets). Tools/BuildingStyles makes the records.
        /// </summary>
        public static int StyleSourceLayer(int layer0Record, int layer)
        {
            switch (layer0Record)
            {
                case 79:
                    return TowerSourceLayers[(layer - OriginalLayers) & 3];
                case 95:
                case 121:
                    return 3;
                default:
                    return -1;
            }
        }
    }
}
