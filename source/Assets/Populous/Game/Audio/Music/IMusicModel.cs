namespace Populous.Audio.Music
{
    /// <summary>How a music set reacts to the fight level (plan F14.8): one instance per match.</summary>
    public interface IMusicModel
    {
        /// <summary>The fight level heard (0 none, 1 our people attack a building area, 2 our people fight).</summary>
        int Level { get; }

        /// <summary>Starts the game music on the <paramref name="game"/> layer.</summary>
        void Begin(IMusicOutput game, IMusicOutput fight);

        /// <summary>The world update's fight level; <paramref name="now"/> in seconds.</summary>
        void SetLevel(int level, double now);

        /// <summary>Called every frame: keeps the next track queued.</summary>
        void Update(IMusicOutput game, IMusicOutput fight, double now);
    }
}
