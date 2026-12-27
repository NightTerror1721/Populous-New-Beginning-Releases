using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Audio;

namespace Populous.Audio.Director
{
    /// <summary>One sound to start (plan F14.3): what, where, whose.</summary>
    public readonly struct SoundRequest
    {
        /// <summary>A request for <paramref name="sound"/>.</summary>
        public SoundRequest(SoundId sound, EntityId source = default, WorldCoord at = default, SoundRequestFlags flags = SoundRequestFlags.None,
            TribeId sourceTribe = default)
        {
            Sound = sound;
            Source = source;
            At = at;
            Flags = flags;
            SourceTribe = sourceTribe;
        }

        /// <summary>The sound.</summary>
        public SoundId Sound { get; }

        /// <summary>The entity the voice follows (none = a point or fixed).</summary>
        public EntityId Source { get; }

        /// <summary>The point, with <see cref="SoundRequestFlags.AtPoint"/>; also the start point of a source.</summary>
        public WorldCoord At { get; }

        /// <summary>Placement flags.</summary>
        public SoundRequestFlags Flags { get; }

        /// <summary>Owner of the source: picks the other-perspective clips when it is not the viewer (D7). Neutral = own.</summary>
        public TribeId SourceTribe { get; }

        /// <summary>A fixed sound (no position).</summary>
        public static SoundRequest FixedSound(SoundId sound) => new SoundRequest(sound, flags: SoundRequestFlags.Fixed);

        /// <summary>A sound at a point.</summary>
        public static SoundRequest AtPoint(SoundId sound, WorldCoord at, TribeId tribe = default) =>
            new SoundRequest(sound, default, at, SoundRequestFlags.AtPoint, tribe);
    }
}
