using Populous.Simulation.Queries;

namespace Populous.UI.Info
{
    /// <summary>
    /// One popup as <see cref="ThingInfoPresenter"/> laid it out this frame, for its view: the parts (popup pixels, y down
    /// from the box's top-left), the box's top-left on screen (pixels, y down) and size, how much of it shows and its dissolve
    /// pattern.
    /// </summary>
    public readonly struct ThingInfoFrame
    {
        private readonly ThingInfoPart[] _parts;

        /// <summary>A frame of the given parts and place.</summary>
        public ThingInfoFrame(ThingInfoPart[] parts, int count, int x, int y, int width, int height, float level, int pattern,
            ThingInfoKind kind, int health)
        {
            _parts = parts;
            Count = count;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Level = level;
            Pattern = pattern;
            Kind = kind;
            Health = health;
        }

        /// <summary>Parts laid out.</summary>
        public int Count { get; }

        /// <summary>The box's left on screen, pixels.</summary>
        public int X { get; }

        /// <summary>The box's top on screen, pixels from the top.</summary>
        public int Y { get; }

        /// <summary>Width with the stalk, popup pixels.</summary>
        public int Width { get; }

        /// <summary>Height with the stalk, popup pixels.</summary>
        public int Height { get; }

        /// <summary>How much shows (the dissolve, 0 … 1).</summary>
        public float Level { get; }

        /// <summary>The dissolve's mask (1 … 13).</summary>
        public int Pattern { get; }

        /// <summary>What the popup shows.</summary>
        public ThingInfoKind Kind { get; }

        /// <summary>A person's health (the 1.5's number over the box).</summary>
        public int Health { get; }

        /// <summary>Part <paramref name="index"/>.</summary>
        public ref readonly ThingInfoPart Part(int index) => ref _parts[index];
    }
}
