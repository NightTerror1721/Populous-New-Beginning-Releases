namespace Populous.Audio.Music
{
    /// <summary>
    /// One music layer (plan F14.8, D11; the 1.5's SFML music slots 0x15127ff20 game, 0x15127ff28 fight): one track at a time,
    /// the next one joined gapless at the end of the current pass. The Unity side schedules on the DSP clock; tests use a fake.
    /// </summary>
    public interface IMusicOutput
    {
        /// <summary>Seconds left in the playing pass (a loop's current round); negative when nothing plays.</summary>
        double Remaining { get; }

        /// <summary>True while a track waits for the end of the current pass.</summary>
        bool HasNext { get; }

        /// <summary>Plays <paramref name="clip"/> now (replacing what plays); <paramref name="maxMs"/> &gt; 0 cuts it there.</summary>
        void Play(string clip, bool loop, int maxMs = 0);

        /// <summary>Plays <paramref name="clip"/> when the current pass ends (the current track stops looping there).</summary>
        void PlayNext(string clip, bool loop, int maxMs = 0);

        /// <summary>Stops everything.</summary>
        void Stop();
    }
}
