using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>What a message icon shows.</summary>
    public enum MessageIconMode : byte
    {
        /// <summary>A HUD sprite (mode 3).</summary>
        Sprite = 0,

        /// <summary>The spell's icon (mode 2, the spell alert).</summary>
        SpellIcon = 1,

        /// <summary>A letter (mode 1, the return zoom's "R").</summary>
        Letter = 2,
    }
}
