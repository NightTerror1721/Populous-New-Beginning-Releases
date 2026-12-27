namespace Populous.Data.Saving
{
    /// <summary>Where a save was taken (plan F17.3 §3.2).</summary>
    public enum SaveKind : byte
    {
        /// <summary>Inside a level: the file holds the match.</summary>
        Level = 1,

        /// <summary>On a campaign's solar-system view (specified, campaign phase): no match in the file.</summary>
        CampaignMap = 2,
    }
}
