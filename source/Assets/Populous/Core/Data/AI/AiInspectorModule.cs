using System;

namespace Populous.Data.AI
{
    /// <summary>The inspector's name of an AI module (text key <c>ai.module.&lt;key&gt;</c>) by its numeric id.</summary>
    public sealed class AiInspectorModule
    {
        /// <summary>Module <paramref name="id"/> named <paramref name="key"/>.</summary>
        public AiInspectorModule(int id, string key)
        {
            Id = id;
            Key = key ?? throw new ArgumentNullException(nameof(key));
        }

        /// <summary>Numeric module id (AiModuleId value).</summary>
        public int Id { get; }

        /// <summary>Name used in text keys and wait entries.</summary>
        public string Key { get; }
    }
}
