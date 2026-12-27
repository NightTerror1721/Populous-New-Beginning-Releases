namespace Populous.UI.Hud.Announcements
{
    /// <summary>What the announcements ask of the game: interface sounds, the side panel, and landing a reward.</summary>
    public interface IAnnounceHost
    {
        /// <summary>Plays an interface sound.</summary>
        void PlaySound(string sound);

        /// <summary>Stops an interface sound.</summary>
        void StopSound(string sound);

        /// <summary>Shows the side panel if hidden.</summary>
        void ShowPanel();

        /// <summary>Shows the panel's spells tab.</summary>
        void ShowSpells();

        /// <summary>Shows the panel's buildings tab.</summary>
        void ShowBuildings();

        /// <summary>The announcement of reward <paramref name="token"/> landed on its button: grant it now.</summary>
        void Land(ulong token);

        /// <summary>A flight landed: the local tribe's waiting slow mana (a killed shaman's share) flows now.</summary>
        void ReleaseMana();
    }
}
