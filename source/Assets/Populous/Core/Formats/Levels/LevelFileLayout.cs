namespace Populous.Formats.Levels
{
    /// <summary>
    /// Offsets and sizes of an original <c>levl*.dat</c> (format version 11). The only place that knows them.
    /// </summary>
    internal static class LevelFileLayout
    {
        /// <summary>Cells per side of every original level.</summary>
        public const int Side = 128;

        /// <summary>Cells of an original level (128 × 128).</summary>
        public const int CellCount = Side * Side;

        public const int HeightsOffset = 0;
        public const int HeightsBytes = CellCount * 2;
        public const int CellLayerBytes = CellCount;
        public const int CellLayerAOffset = 32768;
        public const int CellLayerBOffset = 49152;
        public const int NoAccessOffset = 65536;
        public const int TribeRecordsOffset = 81920;
        public const int TribeRecordBytes = 16;
        public const int TribeRecordCount = 4;
        public const int SunlightOffset = 81984;
        public const int SunlightBytes = 3;
        public const int ObjectsOffset = 81987;
        public const int ObjectRecordBytes = 55;
        public const int ObjectDataOffset = 7;
        public const int ObjectDataBytes = ObjectRecordBytes - ObjectDataOffset;
        public const int ObjectRecordCount = 2000;
        public const int TailOffset = 191987;
        public const int TailBytes = 150;
        public const int FileBytesV11 = 192137;
        public const int FileBytesWithoutTail = TailOffset;

        /// <summary>Format versions from this one on store objects (older files hold only heights).</summary>
        public const int MinVersionWithObjects = 10;

        /// <summary>Highest height value the game uses.</summary>
        public const int MaxHeight = 1024;
    }
}
