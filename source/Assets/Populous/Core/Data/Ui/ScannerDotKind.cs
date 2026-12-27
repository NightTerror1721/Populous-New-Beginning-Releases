using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>What a scanner dot shows.</summary>
    public enum ScannerDotKind : byte
    {
        /// <summary>A wild person (owner 0xff): palette 0xbf, always shown.</summary>
        Wild = 0,

        /// <summary>A tribe's person: tribe colour 1.</summary>
        Person = 1,

        /// <summary>A tribe's shaman: a disc in colour 1 with a dark ring.</summary>
        Shaman = 2,

        /// <summary>A tribe's building: tribe colour 2.</summary>
        Building = 3,

        Discovery = 4,
    }
}
