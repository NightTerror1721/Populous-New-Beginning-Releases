namespace Populous.Conversion.Install
{
    /// <summary>What a folder is, as a copy of the original game.</summary>
    public enum InstallState
    {
        /// <summary>Not one: it has nothing of the original.</summary>
        NotPopulous,

        /// <summary>One that has a file the disk or Windows does not let us read, or a damaged one.</summary>
        Unreadable,

        /// <summary>One that lacks files the import needs.</summary>
        Incomplete,

        /// <summary>One the import can use.</summary>
        Complete,
    }
}
