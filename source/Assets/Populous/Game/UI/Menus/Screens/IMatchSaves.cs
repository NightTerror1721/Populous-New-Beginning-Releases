using Populous.Data.Saving;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The match on screen as the Save and Load screens see it (plan F17.3 S.7): set by the match scene on
    /// <c>MenuServices.MatchSaves</c> (App) while a match runs, null in the main menu.
    /// </summary>
    public interface IMatchSaves
    {
        /// <summary>The mode of the match (picks the save folder).</summary>
        SaveMode Mode { get; }

        /// <summary>The folder its saves go to.</summary>
        string Folder { get; }

        /// <summary>A name for a new save of it (level name and date).</summary>
        string SuggestedName { get; }

        /// <summary>Why it cannot be saved now (a text key: intro, end of the match, replay), or null when it can.</summary>
        string CannotSave { get; }

        /// <summary>Saves it as <paramref name="name"/> with <paramref name="note"/>; returns null, or why it failed.</summary>
        string Save(string name, string note, SaveOrigin origin);

        /// <summary>Loads the save at <paramref name="path"/> into this scene, next frame.</summary>
        void Load(string path);

        /// <summary>
        /// The header a manual save of it would have now (the Save screen's new save: picture, facts, tribes), or null
        /// when there is no match.
        /// </summary>
        SaveHeader Preview();
    }
}
