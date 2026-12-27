namespace Populous.App.Settings
{
    /// <summary>The answers of the key clash dialog.</summary>
    public enum ConflictChoice : byte
    {
        /// <summary>The other action takes this slot's old key.</summary>
        Swap = 0,

        /// <summary>The other action loses the key.</summary>
        Replace = 1,

        /// <summary>Both keep it (they are used at different moments).</summary>
        KeepBoth = 2,
    }
}
