using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Graphics
{
    /// <summary>One screen mode: five presets (0 normal, 2 and 3 the zoom ends).</summary>
    public sealed class OriginalViewMode
    {
        /// <summary>Presets per mode.</summary>
        public const int PresetCount = 5;

        /// <summary>A mode from its presets.</summary>
        public OriginalViewMode(OriginalViewPreset[] presets) =>
            Presets = presets ?? throw new ArgumentNullException(nameof(presets));

        /// <summary>The five presets.</summary>
        public OriginalViewPreset[] Presets { get; }

        /// <summary>Screen width of the mode (from its first preset); 0 = an empty mode.</summary>
        public int ScreenWidth => Presets[0].ScreenWidth;

        /// <summary>Screen height of the mode.</summary>
        public int ScreenHeight => Presets[0].ScreenHeight;
    }
}
