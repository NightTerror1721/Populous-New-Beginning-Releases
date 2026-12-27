using System.Collections.Generic;
using Populous.App.Content;
using Populous.App.Saving;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Data.Saving;
using Populous.UI.Menus.Screens;

namespace Populous.App.Flow
{
    /// <summary>
    /// The save files and the game flow for the Save and Load screens: every mode's folder under
    /// <see cref="SaveEnvironment.Root"/>, <see cref="SaveFiles"/>, <see cref="GameFlow.LoadSave"/>, the main menu and quit.
    /// </summary>
    public sealed class AppSaveScreenServices : ISaveScreenServices
    {
        /// <inheritdoc/>
        public IReadOnlyList<SaveEntry> ListAll()
        {
            var all = new List<SaveEntry>();
            all.AddRange(SaveFiles.List(SaveEnvironment.Folder(SaveMode.Skirmish)));
            all.AddRange(SaveFiles.List(SaveEnvironment.Folder(SaveMode.Level)));
            return all;
        }

        /// <inheritdoc/>
        public SaveCompatibility Compatibility(SaveEntry entry) => SaveEnvironment.Compatibility(entry);

        /// <inheritdoc/>
        public string PathOf(string folder, string name) => SaveFiles.PathOf(folder, name);

        /// <inheritdoc/>
        public void Delete(string path) => SaveFiles.Delete(path);

        /// <inheritdoc/>
        public string Rename(string path, string newName) => SaveFiles.Rename(path, newName);

        /// <inheritdoc/>
        public TribeColours ReadTribeColours()
        {
            try
            {
                return BakedContentReader.ReadTribeColours();
            }
            catch (BinJson2.BJFormatException e)
            {
                throw new ContentFormatException("tribe colours", e.Message, e);
            }
        }

        /// <inheritdoc/>
        public void StartSave(string path) => GameFlow.LoadSave(path);

        /// <inheritdoc/>
        public void Leave(string to)
        {
            if (to == "quit")
            {
                GameFlow.Quit();
            }
            else
            {
                GameFlow.ToMainMenu();
            }
        }
    }
}
