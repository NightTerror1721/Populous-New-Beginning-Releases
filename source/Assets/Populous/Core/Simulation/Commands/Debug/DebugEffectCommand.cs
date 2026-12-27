using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Events;
using Populous.Simulation.Units;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Spawns effect <see cref="Index"/> at a point, or (with <see cref="CueOnly"/>) emits cue <see cref="Index"/> there for the
    /// effect gallery (cheat, plan F10.3: <c>fx.spawn</c>, <c>fx.cue</c>, <c>fx.gallery</c>).
    /// </summary>
    public struct DebugEffectCommand : ICommand
    {
        /// <summary>Effect or cue index.</summary>
        public int Index;

        /// <summary>Emit a cue instead of spawning an effect.</summary>
        public bool CueOnly;

        /// <summary>Where.</summary>
        public WorldCoord At;

        /// <summary>Height above the ground (0 … 32,767).</summary>
        public int Height;

        /// <summary>A command.</summary>
        public DebugEffectCommand(int index, bool cueOnly, WorldCoord at, int height = 0)
        {
            Index = index;
            CueOnly = cueOnly;
            At = at;
            Height = height;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Index;
            payload.B = (CueOnly ? 1 : 0) | ((long)Math.Max(0, Math.Min(32767, Height)) << 1);
            payload.C = At.RawX;
            payload.D = At.RawZ;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Index = (int)Math.Max(-1, Math.Min(65535, payload.A));
            CueOnly = (payload.B & 1) != 0;
            Height = (int)Math.Max(0, Math.Min(32767, payload.B >> 1));
            At = WorldCoord.FromRaw((int)payload.C, (int)payload.D);
        }
    }
}
