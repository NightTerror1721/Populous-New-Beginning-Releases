using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>One music set of <c>audio.json</c> <c>music</c> (clip keys).</summary>
    public sealed class MusicSet
    {
        /// <summary>Name (settings and levels pick a set by it).</summary>
        public string Id = string.Empty;

        /// <summary>How it reacts to fights.</summary>
        public MusicModel Model;

        /// <summary>Front-end track, looped (sounds.txt MENU).</summary>
        public string FrontEnd;

        /// <summary>Game tracks (1.5 GAME) or drones, picked at random.</summary>
        public List<string> Game = new List<string>();

        /// <summary>1.5 fight trios.</summary>
        public List<MusicTrio> Trios = new List<MusicTrio>();

        /// <summary>The original drum banks.</summary>
        public List<MusicBank> Banks = new List<MusicBank>();

        /// <summary>Fight level 1 queues the trio's start this late, ms (1.5: 0x9c4).</summary>
        public int StartDelayMs = 2500;

        /// <summary>Fight level 2 queues the trio's fight this late, ms (1.5: 250).</summary>
        public int FightDelayMs = 250;

        /// <summary>The drone plays at most this long, ms.</summary>
        public int DroneMaxMs = 7000;

        /// <summary>The fight layer plays at this share of the music volume, %.</summary>
        public int FightVolumePercent = 80;

        /// <summary>Every this many consecutive fight loops the bank's alt plays (the original: 4).</summary>
        public int FightAltEvery = 4;
    }
}
