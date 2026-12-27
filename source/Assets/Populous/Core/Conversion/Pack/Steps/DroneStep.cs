using System.Threading;
using Populous.Conversion.Audio;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>
    /// One long piece of music (<see cref="MusicConverter"/>), alone in its family: some 30 MB that the game opens only to play
    /// it, and that would otherwise stay in memory with the rest.
    /// </summary>
    public sealed class DroneStep : IConversionStep
    {
        private readonly int _index;

        /// <summary>The step of drone <paramref name="index"/>.</summary>
        public DroneStep(int index) => _index = index;

        /// <inheritdoc/>
        public string Id => PackFamilies.Drone(_index);

        /// <inheritdoc/>
        public int Weight => 2;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            byte[] remaster = MusicConverter.Remaster(sources.Files, MusicConverter.DroneKey(_index));
            if (remaster != null)
            {
                writer.Data(MusicConverter.DroneKey(_index) + MusicConverter.RemasterExtension, remaster);
                return;
            }

            SoundData drone = MusicConverter.Drone(sources.Files, _index);
            if (drone != null)
            {
                writer.Sound(MusicConverter.DroneKey(_index), drone);
            }
            else
            {
                sources.Note("no music " + MusicConverter.DroneKey(_index));
            }
        }
    }
}
