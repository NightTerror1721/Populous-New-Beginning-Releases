using System.Collections.Generic;
using Populous.Data.Appearance;
using Populous.Data.Saving;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The save files and the game flow as the Save and Load screens use them (implemented by the app).
    /// </summary>
    public interface ISaveScreenServices
    {
        /// <summary>Every save of every mode's folder.</summary>
        IReadOnlyList<SaveEntry> ListAll();

        /// <summary>Whether <paramref name="entry"/> loads with this build's content.</summary>
        SaveCompatibility Compatibility(SaveEntry entry);

        /// <summary>The path a save named <paramref name="name"/> has in <paramref name="folder"/>.</summary>
        string PathOf(string folder, string name);

        /// <summary>Deletes the save at <paramref name="path"/>.</summary>
        void Delete(string path);

        /// <summary>Renames the save at <paramref name="path"/>; returns its new path.</summary>
        string Rename(string path, string newName);

        /// <summary>The colours manifest (tribe colours of the save details).</summary>
        TribeColours ReadTribeColours();

        /// <summary>Starts the match of the save at <paramref name="path"/> (from the main menu).</summary>
        void StartSave(string path);

        /// <summary>Leaves a match: to the main menu, or quits the game when <paramref name="to"/> is <c>quit</c>.</summary>
        void Leave(string to);
    }
}
