using BinJson2;

namespace Populous.Data.Definitions
{
    // Version 9: every tribe plays by the same rules, human or computer. An older file is upgraded before it is read: the human
    // player's value of each human/computer pair is kept and the computer's is dropped.
    public static partial class DefinitionsSerializer
    {
        // The first version with one value for every tribe.
        private const int SameRulesVersion = 9;

        // The DOM in the current layout: an older one is copied and upgraded (the caller's tree is never changed).
        private static BJObject Upgraded(BJObject root, int version)
        {
            if (version >= SameRulesVersion)
            {
                return root;
            }

            BJObject copy = root.DeepClone();
            Rename(Child(copy, "rules"), "humanManaAdjustPercent", "manaAdjustPercent", "computerManaAdjustPercent");
            Drop(Child(copy, "spellRules"), "humanCharges", "computerCharges");
            Rename(Child(copy, "vehicleRules"), "humanVehicleUse", "vehicleUse", "computerVehicleUse");
            Drop(Child(Child(copy, "behaviour"), "wood"), "computerRegrowPercent");
            if (Child(Child(copy, "economy"), "training") is BJObject training
                && training.TryGetArray("mana", out BJArray rows))
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i].TryGetObject(out BJObject row))
                    {
                        Rename(row, "human", "mana", "computer");
                    }
                }
            }

            return copy;
        }

        private static BJObject Child(BJObject parent, string key) =>
            parent != null && parent.TryGetObject(key, out BJObject child) ? child : null;

        // Moves the value of `from` to `to` and drops `dropped` (the computer's value).
        private static void Rename(BJObject dom, string from, string to, string dropped)
        {
            if (dom == null)
            {
                return;
            }

            if (dom.TryGetValue(from, out BJValue value))
            {
                dom.Remove(from);
                dom.Set(to, value);
            }

            dom.Remove(dropped);
        }

        private static void Drop(BJObject dom, params string[] keys)
        {
            if (dom == null)
            {
                return;
            }

            foreach (string key in keys)
            {
                dom.Remove(key);
            }
        }
    }
}
