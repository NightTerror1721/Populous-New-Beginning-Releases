using System;
using System.Reflection;
using Populous.Core.Hashing;

namespace Populous.App.Saving
{
    /// <summary>
    /// Identity of compiled code for saves: a save of the same code and content must load hashing as it was saved; one of other
    /// code is converted and loads without that check. The module version id of a deterministic compile changes only when the
    /// code does. IL2CPP keeps no module version ids (its <c>GetGuidInternal</c> leaves the id empty), so a player build falls
    /// back on the id Unity gives each build (<see cref="Choose"/>).
    /// </summary>
    public static class BuildIdentity
    {
        /// <summary>
        /// The identity to write and compare: <paramref name="code"/> (<see cref="Of"/>) or, when it is empty, the build's own
        /// <paramref name="buildGuid"/>; empty (never the same build) when there is neither.
        /// </summary>
        public static string Choose(string code, string buildGuid)
        {
            if (!string.IsNullOrEmpty(code))
            {
                return code;
            }

            return string.IsNullOrEmpty(buildGuid) || buildGuid.Trim('0').Length == 0 ? string.Empty : "build-" + buildGuid;
        }

        /// <summary>The identity of <paramref name="assemblies"/>, 8 hex digits; empty when one has no module version id.</summary>
        public static string Of(params Assembly[] assemblies)
        {
            var hasher = new StateHasher(0x4255_494c);
            for (int i = 0; i < assemblies.Length; i++)
            {
                Guid id;
                try
                {
                    id = assemblies[i].ManifestModule.ModuleVersionId;
                }
                catch (NotSupportedException)
                {
                    return string.Empty;
                }

                if (id == Guid.Empty)
                {
                    return string.Empty;
                }

                hasher.Add(new ReadOnlySpan<byte>(id.ToByteArray()));
            }

            return hasher.Finish().ToString("x8");
        }
    }
}
