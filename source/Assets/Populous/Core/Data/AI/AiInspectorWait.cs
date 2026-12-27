using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>
    /// Why a module sent nothing at its last think, for the inspector: module key + wait name (AiWait) → explanation
    /// (text keys <c>ai.why.&lt;module&gt;.&lt;wait&gt;</c> and <c>….d</c>) and the parameters that control it.
    /// </summary>
    public sealed class AiInspectorWait
    {
        /// <summary>The explanation of <paramref name="wait"/> in <paramref name="module"/>.</summary>
        public AiInspectorWait(string module, string wait, IReadOnlyList<string> parameters)
        {
            Module = module ?? throw new ArgumentNullException(nameof(module));
            Wait = wait ?? throw new ArgumentNullException(nameof(wait));
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        }

        /// <summary>Module key (<see cref="AiInspectorModule.Key"/>).</summary>
        public string Module { get; }

        /// <summary>Wait name (an AiWait value).</summary>
        public string Wait { get; }

        /// <summary>Parameter ids that change it.</summary>
        public IReadOnlyList<string> Parameters { get; }
    }
}
