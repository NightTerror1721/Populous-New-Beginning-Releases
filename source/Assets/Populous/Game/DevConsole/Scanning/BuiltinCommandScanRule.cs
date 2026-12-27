using System;
using System.Collections.Generic;
using System.Reflection;
using QFSW.QC;

namespace Populous.DevConsole.Scanning
{
    /// <summary>
    /// Keeps only the harmless commands Quantum Console brings (first-release plan, PR A; the command registry's
    /// review): help, the console's own settings, macros and scripts, read-only inspection, graphics and screen, key binds.
    /// Every other built-in is dropped, chiefly those that could change the match behind the commands' back or
    /// reach outside the game: reflection (<c>call-static</c>, <c>call-instance</c>), C# (<c>exec</c>), HTTP, files,
    /// scenes, GameObjects, namespaces, <c>quit</c>, <c>time-scale</c>, the registry's writers and the demo scene's commands.
    /// QC finds this rule by itself (any <see cref="IQcScanRule"/> with a public constructor).
    /// </summary>
    public sealed class BuiltinCommandScanRule : IQcScanRule
    {
        private static readonly HashSet<string> Kept = new HashSet<string>(StringComparer.Ordinal)
        {
            // help
            "help", "manual", "man", "commands", "all-commands", "user-commands", "command-count",
            // the console itself
            "clear", "verbose-errors", "verbose-logging", "logging-level", "max-logs",
            // scripts and macros
            "qc-script-extern", "#define", "remove-macro", "clear-macros", "all-macros", "dump-macros", "load-macros",
            // reading only
            "display-registry", "get-object-info", "get-scene-hierarchy", "enum-info",
            // graphics and screen
            "max-fps", "vsync", "msaa", "fullscreen", "current-resolution", "supported-resolutions", "set-resolution", "screen-dpi",
            "capture-screenshot",
            // others
            "start-coroutine", "bind", "unbind", "unbind-all", "display-bindings",
        };

        /// <inheritdoc />
        public ScanRuleResult ShouldScan<T>(T entity) where T : ICustomAttributeProvider
        {
            if (entity is Assembly assembly)
            {
                return HasCommands(assembly.GetName().Name) ? ScanRuleResult.Accept : ScanRuleResult.Reject;
            }

            if (!(entity is MemberInfo member) || entity is Type || !IsQuantumConsole(member.DeclaringType))
            {
                return ScanRuleResult.Accept; // our own commands, and the types QC walks through
            }

            foreach (CommandAttribute command in member.GetCustomAttributes<CommandAttribute>())
            {
                if (!IsKept(command.Alias))
                {
                    return ScanRuleResult.Reject;
                }
            }

            return ScanRuleResult.Accept;
        }

        /// <summary>True when the built-in command <paramref name="name"/> is kept.</summary>
        public static bool IsKept(string name) => name != null && Kept.Contains(name);

        /// <summary>
        /// True for the assemblies that may hold commands: ours that may use QC (ARCHITECTURE §4.1) and QC's own but its demo. The table is
        /// made on the main thread when the console first opens, so the rest of the game's types are not walked.
        /// </summary>
        public static bool HasCommands(string assemblyName) => assemblyName == "Populous.DevConsole" || assemblyName == "Populous.App"
            || (IsQuantumConsole(assemblyName) && !IsDemo(assemblyName));

        /// <summary>True for the assembly of QC's demo scene.</summary>
        public static bool IsDemo(string assemblyName) => string.Equals(assemblyName, "QFSW.QC.Demo", StringComparison.Ordinal);

        private static bool IsQuantumConsole(Type type) => IsQuantumConsole(type?.Assembly.GetName().Name);

        private static bool IsQuantumConsole(string assemblyName) =>
            assemblyName != null && (assemblyName == "QFSW.QC" || assemblyName.StartsWith("QFSW.QC.", StringComparison.Ordinal));
    }
}
