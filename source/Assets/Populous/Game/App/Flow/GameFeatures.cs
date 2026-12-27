using Populous.Core.Diagnostics;

namespace Populous.App.Flow
{
    /// <summary>
    /// What this version of the game offers (first-release plan, PR A): the first release is skirmish and watching AI matches
    /// only, so the campaign is shown in the editor and development builds alone. The menus read these through conditions
    /// (<c>feature.campaign</c>), so turning a feature on later needs no change to <c>screens.json</c>.
    /// </summary>
    public static class GameFeatures
    {
        /// <summary>The campaign (the original levels) can be played.</summary>
        public static bool Campaign => DevBuild.Enabled;
    }
}
