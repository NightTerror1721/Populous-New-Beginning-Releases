using Populous.Formats.Models;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>The object bank of building styles 5 … 8, in the original's file formats.</summary>
    public sealed class StyleBankFiles
    {
        /// <summary>A bank.</summary>
        public StyleBankFiles(byte[] objects, byte[] faces, byte[] points)
        {
            Objects = objects;
            Faces = faces;
            Points = points;
        }

        /// <summary>The OBJS file.</summary>
        public byte[] Objects { get; }

        /// <summary>The FACS file.</summary>
        public byte[] Faces { get; }

        /// <summary>The PNTS file.</summary>
        public byte[] Points { get; }

        /// <summary>The bank read.</summary>
        public OriginalModelBank ToBank() => ModelBankReader.Read(-1, Objects, Faces, Points, "building styles");
    }
}
