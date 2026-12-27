namespace Populous.Conversion.Models.Styles
{
    /// <summary>What a style does to one <see cref="RoofPart"/> and the walls under it.</summary>
    internal readonly struct BodyEdit
    {
        /// <summary>An edit.</summary>
        public BodyEdit(double width, double height, double moveX = 0, double moveY = 0, double moveZ = 0, double orbit = 0)
        {
            Width = width;
            Height = height;
            MoveX = moveX;
            MoveY = moveY;
            MoveZ = moveZ;
            Orbit = orbit;
        }

        /// <summary>Scale across.</summary>
        public double Width { get; }

        /// <summary>Scale upwards.</summary>
        public double Height { get; }

        /// <summary>Move, in cells.</summary>
        public double MoveX { get; }

        /// <summary>Move, in cells.</summary>
        public double MoveY { get; }

        /// <summary>Move, in cells.</summary>
        public double MoveZ { get; }

        /// <summary>Turn around the main part, in radians.</summary>
        public double Orbit { get; }
    }
}
