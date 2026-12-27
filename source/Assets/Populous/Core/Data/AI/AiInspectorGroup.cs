using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>A group of AI parameters in the inspector (text key <c>ai.group.&lt;id&gt;</c>), in the order shown.</summary>
    public sealed class AiInspectorGroup
    {
        /// <summary>A group <paramref name="id"/> of <paramref name="parameters"/> (parameter ids).</summary>
        public AiInspectorGroup(string id, IReadOnlyList<string> parameters)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        }

        /// <summary>Group id.</summary>
        public string Id { get; }

        /// <summary>Parameter ids.</summary>
        public IReadOnlyList<string> Parameters { get; }
    }
}
