using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Simulation.Entities;

namespace Populous.Presentation.People
{
    /// <summary>
    /// (pose, carrying wood) → clip (plan F8, D21, F8.7), from <c>people.json</c> <c>poseClips</c>: the carrying clip
    /// first when the person carries wood, then the pose's clip, then its fallback, then <c>stand</c>. Arrays by pose
    /// number, so a lookup allocates nothing.
    /// </summary>
    public sealed class PoseClipTable
    {
        private readonly string[] _clip = new string[PoseClipDefinition.PoseNames.Length];
        private readonly string[] _carrying = new string[PoseClipDefinition.PoseNames.Length];
        private readonly string[] _fallback = new string[PoseClipDefinition.PoseNames.Length];
        private readonly int[] _holdTicks = new int[PoseClipDefinition.PoseNames.Length];
        private readonly int[] _holdRandomTurns = new int[PoseClipDefinition.PoseNames.Length];
        private readonly bool[] _once = new bool[PoseClipDefinition.PoseNames.Length];
        private readonly bool[] _still = new bool[PoseClipDefinition.PoseNames.Length];

        /// <summary>
        /// A table of <paramref name="rows"/> (null = <see cref="PoseClipDefinition.Defaults"/>); poses without a row show
        /// <c>stand</c>. <paramref name="ticksPerTurn"/> converts the holds (4 at 48 ticks per second).
        /// </summary>
        public PoseClipTable(IReadOnlyList<PoseClipDefinition> rows = null, int ticksPerTurn = 4)
        {
            TicksPerTurn = System.Math.Max(1, ticksPerTurn);
            foreach (PoseClipDefinition row in rows ?? PoseClipDefinition.Defaults)
            {
                int pose = row.PoseIndex;
                _clip[pose] = row.Clip;
                _carrying[pose] = row.Carrying;
                _fallback[pose] = row.Fallback;
                _holdTicks[pose] = row.HoldTurns * TicksPerTurn;
                _holdRandomTurns[pose] = row.HoldRandomTurns;
                _once[pose] = row.Once;
                _still[pose] = row.Still;
            }
        }

        /// <summary>Ticks per game turn of the holds.</summary>
        public int TicksPerTurn { get; }

        /// <summary>The hold of <paramref name="pose"/>: shortest ticks and random extra turns (0, 0 = the clip loops).</summary>
        public void HoldOf(UnitPose pose, out int holdTicks, out int holdRandomTurns)
        {
            int index = (int)pose;
            bool known = (uint)index < (uint)_clip.Length;
            holdTicks = known ? _holdTicks[index] : 0;
            holdRandomTurns = known ? _holdRandomTurns[index] : 0;
        }

        /// <summary>True when <paramref name="pose"/> plays its clip once and holds the last frame.</summary>
        public bool OnceOf(UnitPose pose) => (uint)(int)pose < (uint)_once.Length && _once[(int)pose];

        /// <summary>True when <paramref name="pose"/> shows its clip's first frame only.</summary>
        public bool StillOf(UnitPose pose) => (uint)(int)pose < (uint)_still.Length && _still[(int)pose];

        /// <summary>The default table.</summary>
        public static PoseClipTable Default { get; } = new PoseClipTable();

        /// <summary>The clip names to try for <paramref name="pose"/>, best first (carrying, clip, fallback); null entries are skipped.</summary>
        public void Candidates(UnitPose pose, bool carrying, out string first, out string second, out string third)
        {
            int index = (int)pose;
            if ((uint)index >= (uint)_clip.Length)
            {
                first = second = third = null;
                return;
            }

            first = carrying ? _carrying[index] : null;
            second = _clip[index];
            third = _fallback[index];
        }

        /// <summary>The clip of <paramref name="look"/> for <paramref name="pose"/>; <c>stand</c> (or the look's fallback) when none is there.</summary>
        public PersonClip Resolve(PersonLook look, TribeId owner, UnitPose pose, bool carrying)
        {
            int index = (int)pose;
            if ((uint)index >= (uint)_clip.Length)
            {
                return ResolveByName(look, owner, pose, carrying);
            }

            // Resolved once per look, owner, pose and wood (plan F18.1 P6): the names are looked up by string only the first time.
            PersonClip[] resolved = look.ResolvedClips(this, owner, _clip.Length * 2);
            int wood = carrying ? 1 : 0;
            int at = (index * 2) + wood;
            PersonClip clip = resolved[at];
            if (clip == null)
            {
                clip = ResolveByName(look, owner, pose, carrying);
                resolved[at] = clip;
            }

            return clip;
        }

        private PersonClip ResolveByName(PersonLook look, TribeId owner, UnitPose pose, bool carrying)
        {
            Candidates(pose, carrying, out string first, out string second, out string third);
            if ((first != null && look.TryGetClip(owner, first, out PersonClip clip))
                || (second != null && look.TryGetClip(owner, second, out clip))
                || (third != null && look.TryGetClip(owner, third, out clip)))
            {
                return clip;
            }

            return look.GetClipOrFallback(owner, PersonViewContext.StandClip);
        }
    }
}
