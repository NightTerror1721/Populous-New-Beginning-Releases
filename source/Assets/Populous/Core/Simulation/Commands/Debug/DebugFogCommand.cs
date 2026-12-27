using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Cheat ("debug.fog", plan F13.12 A.8): changes a tribe's fog of war like a script would (console <c>fog.reveal-all</c>,
    /// <c>fog.hide-all</c>, <c>fog.reveal</c>). Tribe neutral = every tribe.
    /// </summary>
    public struct DebugFogCommand : ICommand
    {
        /// <summary>The whole map seen for good.</summary>
        public const int RevealAll = 1;

        /// <summary>Everything explored and revealed is forgotten (what the tribe sees now stays).</summary>
        public const int HideAll = 2;

        /// <summary>A disc seen for good (the original's Reveal Fog Area).</summary>
        public const int Reveal = 3;

        /// <summary><see cref="RevealAll"/>, <see cref="HideAll"/> or <see cref="Reveal"/>.</summary>
        public int Action;

        /// <summary>The tribe; neutral = all.</summary>
        public TribeId Tribe;

        /// <summary>Disc centre column (wrapped).</summary>
        public int CellX;

        /// <summary>Disc centre row (wrapped).</summary>
        public int CellZ;

        /// <summary>Disc radius, cells.</summary>
        public int Radius;

        /// <summary>A command.</summary>
        public DebugFogCommand(int action, TribeId tribe, int cellX = 0, int cellZ = 0, int radius = 0)
        {
            Action = action;
            Tribe = tribe;
            CellX = cellX;
            CellZ = cellZ;
            Radius = radius;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Action | (Tribe.Raw << 8);
            payload.B = CellX;
            payload.C = CellZ;
            payload.D = Radius;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Action = (int)(payload.A & 0xff);
            int raw = (int)((payload.A >> 8) & 0xff);
            Tribe = raw >= 1 && raw <= TribeId.MaxTribes ? TribeId.FromRaw(raw) : TribeId.Neutral;
            CellX = (int)payload.B;
            CellZ = (int)payload.C;
            Radius = (int)Math.Max(0, Math.Min(Populous.Data.Definitions.VisibilityRules.RadiusLimit, payload.D));
        }
    }
}
