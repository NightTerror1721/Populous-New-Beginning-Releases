using Populous.Data.Definitions;
using Populous.Formats.Models;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The Angel of Death's body as the simulation needs it (<see cref="UnitBody"/>), from the campaign's object bank: object
    /// 0x45 flying and 0x3e diving, both animated through their morph slot (<c>objects/morph0-k.dat</c> slots 5 and 4, first
    /// keyframes 0x46 and 0x3f); the hand point is that keyframe's point 6.
    /// </summary>
    public static class UnitBodyImporter
    {
        /// <summary>Pose objects and their first keyframes: flying, diving.</summary>
        public static readonly (int Model, int Keyframe)[] AngelPoses = { (0x45, 0x46), (0x3e, 0x3f) };

        /// <summary>The model point the victim is held at.</summary>
        public const int HoldPoint = 6;

        /// <summary>The angel's body from <paramref name="bank"/>, or null when the bank lacks its objects.</summary>
        public static UnitBody Angel(OriginalModelBank bank, OriginalShape[] shapes)
        {
            if (bank == null)
            {
                return null;
            }

            var hold = new int[AngelPoses.Length * 3];
            var faces = new BuildingFaceSet[AngelPoses.Length];
            int scale = 0;
            for (int p = 0; p < AngelPoses.Length; p++)
            {
                (int model, int keyframe) = AngelPoses[p];
                if (model >= bank.Count || keyframe >= bank.Count || bank[model].IsEmpty || bank[keyframe].IsEmpty
                    || bank[keyframe].PointCount != bank[model].PointCount || bank[keyframe].PointCount <= HoldPoint)
                {
                    return null;
                }

                OriginalModel key = bank[keyframe];
                OriginalModelPoint point = bank.PointOf(in key, HoldPoint);
                hold[p * 3] = point.X;
                hold[(p * 3) + 1] = point.Y;
                hold[(p * 3) + 2] = point.Z;
                faces[p] = BuildingFacesImporter.Of(bank, model, shapes, keyframe);
                scale = bank[model].Scale;
            }

            return new UnitBody(scale, hold, faces);
        }
    }
}
