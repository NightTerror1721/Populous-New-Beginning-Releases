namespace Populous.Data.Ui
{
    public enum BoxContext : byte
    {
        /// <summary>The main menus (over the front-end backdrop).</summary>
        FrontEnd = 0,

        /// <summary>A match (pause, options, load / save, message box).</summary>
        InGame = 1,
    }
}
