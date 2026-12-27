using System;
using System.Collections.Generic;
using Populous.Formats.Animations;
using Populous.Formats.Binary;

namespace Populous.Conversion.People
{
    /// <summary>
    /// Every animation entry of the original as a clip of one of our looks (F5 D20), plus the animations no entry uses
    /// as clips of the look <c>unclassified</c>. Pure: built from the tables only.
    /// </summary>
    public sealed class PeopleImportPlan
    {
        /// <summary>Looks in the order of the manifest.</summary>
        public static readonly string[] LookOrder =
        {
            "wild", "brave", "warrior", "preacher", "spy", "firewarrior", "shaman", "angel", OriginalPersonAnimations.UnclassifiedLook,
        };

        private PeopleImportPlan()
        {
        }

        /// <summary>Clips by look (in <see cref="LookOrder"/>) and first entry.</summary>
        public List<PeopleClipSource> Clips { get; } = new List<PeopleClipSource>();

        /// <summary>Animal entries: no drawings of their own here (creatures come with their phase).</summary>
        public List<int> CreatureEntries { get; } = new List<int>();

        /// <summary>Animations no entry draws.</summary>
        public List<int> UnclassifiedAnimations { get; } = new List<int>();

        /// <summary>Things worth a line in the report.</summary>
        public List<string> Notes { get; } = new List<string>();

        /// <summary>
        /// The plan for a set of tables. The animations the 1.5 appends to the original's 99 (animals) are unclassified: a copy
        /// without the patch gives the same clips but those.
        /// </summary>
        /// <exception cref="OriginalFormatException">An entry draws an animation the tables do not have.</exception>
        public static PeopleImportPlan Build(int animationCount)
        {
            var plan = new PeopleImportPlan();
            var byKey = new Dictionary<string, PeopleClipSource>(StringComparer.Ordinal);
            var used = new bool[animationCount];
            var order = new List<PeopleClipSource>();
            for (int entry = 0; entry < OriginalPersonAnimations.EntryCount; entry++)
            {
                string look = OriginalPersonAnimations.LookOf(entry);
                if (look == OriginalPersonAnimations.CreatureLook)
                {
                    plan.CreatureEntries.Add(entry);
                    continue;
                }

                int animation = OriginalPersonAnimations.AnimationOf(entry);
                int row = OriginalPersonAnimations.DrawRowOf(entry);
                bool perTribeAnimation = OriginalPersonAnimations.IsPerTribeAnimation(entry);
                string clip = OriginalPersonAnimations.ClipOf(entry);
                string key = look + "/" + clip;
                if (byKey.TryGetValue(key, out PeopleClipSource existing))
                {
                    if (existing.Animation == animation && existing.Row == row)
                    {
                        existing.Entries.Add(entry);
                        continue;
                    }

                    plan.Notes.Add("entry " + entry + " (" + OriginalPersonAnimations.OriginalNameOf(entry) + ") draws differently from "
                        + key + "; imported as " + clip + "-2");
                    clip += "-2";
                    key = look + "/" + clip;
                }

                var source = new PeopleClipSource(look, clip, animation, perTribeAnimation, row, look != "wild");
                source.Entries.Add(entry);
                byKey[key] = source;
                order.Add(source);
                for (int layer = 0; layer < (perTribeAnimation ? OriginalPersonAnimations.TribeLayers : 1); layer++)
                {
                    int drawn = animation + layer;
                    if (drawn < animationCount)
                    {
                        used[drawn] = true;
                    }
                    else
                    {
                        // The clip cannot be composed for that tribe: stop here with the reason, not later in the composer.
                        throw new OriginalFormatException("data/V*-0.ANI", 0, key + " layer " + layer + " needs animation " + drawn + ", past the "
                            + animationCount + " in the tables");
                    }
                }
            }

            NoteSharedShamanAnimations(plan, order, animationCount);
            for (int animation = 0; animation < animationCount; animation++)
            {
                if (!used[animation])
                {
                    plan.UnclassifiedAnimations.Add(animation);
                    order.Add(new PeopleClipSource(OriginalPersonAnimations.UnclassifiedLook,
                        OriginalPersonAnimations.UnclassifiedClipOf(animation), animation, false, 0, true));
                }
            }

            foreach (string look in LookOrder)
            {
                foreach (PeopleClipSource source in order)
                {
                    if (source.Look == look)
                    {
                        plan.Clips.Add(source);
                    }
                }
            }

            return plan;
        }

        // A shaman clip of tribe layer k draws animation base + k; when that is another clip's own animation the original shows
        // the same drawing for both, which the report should say.
        private static void NoteSharedShamanAnimations(PeopleImportPlan plan, List<PeopleClipSource> clips, int animationCount)
        {
            foreach (PeopleClipSource shaman in clips)
            {
                if (!shaman.PerTribeAnimation)
                {
                    continue;
                }

                for (int layer = 1; layer < OriginalPersonAnimations.TribeLayers; layer++)
                {
                    int drawn = shaman.Animation + layer;
                    foreach (PeopleClipSource other in clips)
                    {
                        if (other != shaman && other.Animation == drawn && drawn < animationCount)
                        {
                            plan.Notes.Add(shaman.Look + "/" + shaman.Clip + " of tribe layer " + layer + " draws animation " + drawn
                                + ", also the animation of " + other.Look + "/" + other.Clip);
                        }
                    }
                }
            }
        }
    }
}
