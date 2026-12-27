using System;
using Populous.Core.Spatial;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// Selects people of the acting tribe by follower type and <see cref="Tribes.FollowerBucket"/> (the followers page's
    /// clicks, plan F13.4): one, five (Ctrl) or all (Shift); optionally only those near the view point (local mode, radius
    /// <see cref="Tribes.FollowerCensus.LocalRadiusUnits"/>). With a limit, people not yet selected come first, so repeated
    /// clicks walk through the bucket. People inside buildings are taken too (<see cref="SelectionModel.IsListSelectable"/>); an
    /// order brings them out first.
    /// </summary>
    public struct SelectByQueryCommand : ICommand
    {
        /// <summary>Any follower type.</summary>
        public const int AnyType = -1;

        /// <summary>Unit definition index of the type, or <see cref="AnyType"/>.</summary>
        public int Type;

        /// <summary>Any bucket (the totals row's per-type counts).</summary>
        public const int AnyBucket = -1;

        /// <summary>The bucket (<see cref="Tribes.FollowerBucket"/> or a vehicle bucket), or <see cref="AnyBucket"/>.</summary>
        public int Bucket;

        /// <summary>Most people to select; 0 = all.</summary>
        public int Limit;

        /// <summary>Replace or add.</summary>
        public SelectionMode Mode;

        /// <summary>Only people near <see cref="Centre"/>.</summary>
        public bool Local;

        /// <summary>The view point (local mode).</summary>
        public WorldCoord Centre;

        /// <summary>A query.</summary>
        public SelectByQueryCommand(int type, int bucket, int limit, SelectionMode mode, bool local = false, WorldCoord centre = default)
        {
            Type = type;
            Bucket = bucket;
            Limit = limit;
            Mode = mode;
            Local = local;
            Centre = centre;
        }

        /// <inheritdoc/>
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Type;
            payload.B = SelectionCommandFields.Pack(Bucket, Limit);
            payload.C = (long)Mode | (Local ? 1L << 8 : 0L);
            payload.D = SelectionCommandFields.Pack(Centre.RawX, Centre.RawZ);
        }

        /// <inheritdoc/>
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Type = payload.A >= AnyType && payload.A <= ushort.MaxValue ? (int)payload.A : int.MinValue;
            Bucket = SelectionCommandFields.High(payload.B);
            Limit = SelectionCommandFields.Low(payload.B);
            Mode = SelectionCommandFields.ReadMode(payload.C & 0xff);
            Local = (payload.C & (1L << 8)) != 0;
            Centre = SelectionCommandFields.ReadCoord(payload.D);
        }
    }
}
