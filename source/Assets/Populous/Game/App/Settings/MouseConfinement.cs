namespace Populous.App.Settings
{
    /// <summary>
    /// The <c>controls.mouseConfine</c> option (first release, PR B): whether the pointer is kept inside the window
    /// (<c>Cursor.lockState = Confined</c>). Never while the window has no focus, so Alt + Tab and other windows still get the
    /// pointer.
    /// </summary>
    public static class MouseConfinement
    {
        /// <summary>True when the pointer should stay in the window for <paramref name="mode"/>.</summary>
        public static bool Wanted(string mode, bool inMatch, bool focused)
        {
            if (!focused)
            {
                return false;
            }

            switch (mode)
            {
                case "always":
                    return true;
                case "never":
                    return false;
                default:
                    return inMatch; // "match"
            }
        }
    }
}
