using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>
    /// The AI inspector's data (<c>Content/AI/inspector.json</c>): parameter groups, module names and the explanations of
    /// why a module waits. Texts are in the <c>Ui</c> table; this only says which keys and parameters go together, so a mod
    /// adding a module or parameters extends the inspector without code.
    /// </summary>
    public sealed class AiInspectorCatalog
    {
        /// <summary>A catalog of <paramref name="groups"/>, <paramref name="modules"/> and <paramref name="waits"/>.</summary>
        public AiInspectorCatalog(IReadOnlyList<AiInspectorGroup> groups, IReadOnlyList<AiInspectorModule> modules,
            IReadOnlyList<AiInspectorWait> waits)
        {
            Groups = groups ?? throw new ArgumentNullException(nameof(groups));
            Modules = modules ?? throw new ArgumentNullException(nameof(modules));
            Waits = waits ?? throw new ArgumentNullException(nameof(waits));
        }

        /// <summary>An empty catalog (every parameter in one "other" group, modules by number, no explanations).</summary>
        public static AiInspectorCatalog Empty { get; } =
            new AiInspectorCatalog(Array.Empty<AiInspectorGroup>(), Array.Empty<AiInspectorModule>(), Array.Empty<AiInspectorWait>());

        /// <summary>Parameter groups in display order.</summary>
        public IReadOnlyList<AiInspectorGroup> Groups { get; }

        /// <summary>Module names.</summary>
        public IReadOnlyList<AiInspectorModule> Modules { get; }

        /// <summary>Wait explanations.</summary>
        public IReadOnlyList<AiInspectorWait> Waits { get; }
    }
}
