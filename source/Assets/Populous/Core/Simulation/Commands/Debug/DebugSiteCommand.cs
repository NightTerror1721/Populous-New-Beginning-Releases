using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Cheat ("debug.site", plan F9.15): creates, relocates or removes a tribe's reincarnation site, or switches its
    /// reincarnation off or on, like a script would (console <c>site.create</c>, <c>site.relocate</c>, <c>site.remove</c>,
    /// <c>site.off</c>, <c>site.on</c>).
    /// </summary>
    public struct DebugSiteCommand : ICommand
    {
        /// <summary>A new site for a tribe without one.</summary>
        public const int Create = 1;

        /// <summary>The site is gone here and appears there.</summary>
        public const int Relocate = 2;

        /// <summary>The site is removed.</summary>
        public const int Remove = 3;

        /// <summary>The tribe's reincarnation is switched off (plan F9.15b D9).</summary>
        public const int SwitchOff = 4;

        /// <summary>The tribe's reincarnation is switched on.</summary>
        public const int SwitchOn = 5;

        /// <summary><see cref="Create"/>, <see cref="Relocate"/>, <see cref="Remove"/>, <see cref="SwitchOff"/> or <see cref="SwitchOn"/>.</summary>
        public int Action;

        /// <summary>The tribe.</summary>
        public TribeId Tribe;

        /// <summary>Centre column (wrapped).</summary>
        public int CellX;

        /// <summary>Centre row (wrapped).</summary>
        public int CellZ;

        /// <summary>Site height, or −1 for the moved-site rule (create: the ground at the centre).</summary>
        public int Height;

        /// <summary>A command.</summary>
        public DebugSiteCommand(int action, TribeId tribe, int cellX, int cellZ, int height = -1)
        {
            Action = action;
            Tribe = tribe;
            CellX = cellX;
            CellZ = cellZ;
            Height = height;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Action | (Tribe.Raw << 8);
            payload.B = CellX;
            payload.C = CellZ;
            payload.D = Height;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            int packed = unchecked((int)payload.A);
            Action = packed & 0xff;
            int tribe = (packed >> 8) & 0xff;
            Tribe = tribe <= TribeId.MaxTribes ? TribeId.FromRaw(tribe) : TribeId.Neutral;
            CellX = unchecked((int)payload.B);
            CellZ = unchecked((int)payload.C);
            Height = payload.D < int.MinValue || payload.D > int.MaxValue ? -1 : (int)payload.D;
        }
    }
}
