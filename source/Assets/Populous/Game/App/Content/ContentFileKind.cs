using System;
using System.IO;
using Populous.Data.Content;

namespace Populous.App.Content
{
    /// <summary>How a content file was found.</summary>
    public enum ContentFileKind
    {
        /// <summary>Neither <c>&lt;name&gt;.bjson</c> nor <c>&lt;name&gt;.json</c> exists.</summary>
        NotFound = 0,

        /// <summary><c>&lt;name&gt;.bjson</c>, the baked container (the base game).</summary>
        Baked = 1,

        /// <summary><c>&lt;name&gt;.json</c>, plain JSON (mods, F5 D19).</summary>
        Json = 2,
    }
}
