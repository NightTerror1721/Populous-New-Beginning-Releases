using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Audio;

namespace Populous.Audio.Voices
{
    /// <summary>One voice slot of the <see cref="Director.AudioDirector"/> (plan F14.3). Plain data, no Unity.</summary>
    public struct VoiceState
    {
        /// <summary>The slot is playing.</summary>
        public bool Active;

        /// <summary>The sound it plays.</summary>
        public SoundId Sound;

        /// <summary>The entity it follows (none = a point or fixed).</summary>
        public EntityId Source;

        /// <summary>Its point (the source's last known position).</summary>
        public WorldCoord At;

        /// <summary>Positional (false = fixed: full volume, centred).</summary>
        public bool Positional;

        /// <summary>The tribe it was asked for (neutral: its source's, if any).</summary>
        public TribeId Tribe;

        /// <summary>The sound's priority (0 … 255).</summary>
        public int Priority;

        /// <summary>Volume now on the original's 0 … 127 scale.</summary>
        public int Volume127;

        /// <summary>Steal attenuation now (0 … 7).</summary>
        public int Attenuation;

        /// <summary>Loops until stopped.</summary>
        public bool Loop;

        /// <summary>
        /// A loop of several clips: each clip plays once and the next one, at random, follows on the same voice.
        /// </summary>
        public bool Chain;

        /// <summary>The clips are the sound's <c>otherClips</c> (another tribe's voice set).</summary>
        public bool OtherClips;

        /// <summary>Exclusive group index (−1 = none).</summary>
        public int Group;

        /// <summary>The source is the local player's shaman.</summary>
        public bool OwnShaman;

        /// <summary>When it started (seconds, the director's clock).</summary>
        public double StartedAt;

        /// <summary>Last request of this loop (seconds of the director's hold clock): a repeated loop request refreshes the voice instead of starting another.</summary>
        public double LastRequest;

        /// <summary>A held loop: it ends when not asked for again in time (<see cref="Director.SoundRequestFlags.Held"/>).</summary>
        public bool Held;

        /// <summary>Pan sent last (−1 … +1), for the modern profile's smoothing.</summary>
        public float Pan;

        /// <summary>Fading out: no longer counted, freed when the output reports it silent.</summary>
        public bool Stopping;
    }
}
