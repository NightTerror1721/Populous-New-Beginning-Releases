namespace Populous.Core.Hashing
{
    /// <summary>
    /// A value that writes its simulation-relevant fields into a <see cref="StateHasher"/>, field by field and in a
    /// fixed order. Never hash a struct's raw memory instead: its padding bytes are undefined and differ between runs.
    /// </summary>
    public interface IStateHashable
    {
        /// <summary>Adds every field that matters for determinism to <paramref name="hasher"/>.</summary>
        void AppendTo(ref StateHasher hasher);
    }
}
