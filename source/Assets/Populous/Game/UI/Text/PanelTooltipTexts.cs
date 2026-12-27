using System;
using Populous.Data.Definitions;

namespace Populous.UI.Text
{
    /// <summary>
    /// The original texts of the side panel's page buttons: spells 814–833 and 834 "not available yet"; buildings 768–776 and
    /// 900; followers page 777–812 ("Followers" then brave, warrior, firewarrior, preacher, spy). A spell, building, row or
    /// type the original has not falls back to the <c>Ui</c> table (<c>spell-{id}</c>, <c>building-{id}</c>,
    /// <c>follower-{row}-{unit}</c>) so a mod can name it.
    /// </summary>
    public static class PanelTooltipTexts
    {
        private static readonly string[] SpellIds =
        {
            "blast", "lightning", "whirlwind", "insect-plague", "invisibility", "hypnotism", "firestorm", "ghost-army", "erosion",
            "swamp", "land-bridge", "angel-of-death", "earthquake", "flatten", "volcano", "convert", "shield", "teleport",
            "armageddon", "bloodlust",
        };

        private static readonly string[] BuildingIds =
        {
            "hut", "tower", "warrior-training", "temple", "spy-training", "firewarrior-training", "boathouse", "balloon-hut",
            "guard-post",
        };

        // The followers page rows and their first text (the "Followers" cell of the row).
        private static readonly string[] Rows = { "selected", "idle", "housed", "busy", "boats", "balloons" };
        private static readonly int[] RowFirst = { 777, 783, 789, 795, 801, 807 };

        /// <summary>A spell button that is not available yet (834).</summary>
        public static readonly TextKey SpellUnavailable = OriginalText.Id(834);

        /// <summary>A building button that is not available yet (900).</summary>
        public static readonly TextKey BuildingUnavailable = OriginalText.Id(900);

        /// <summary>The tooltip of spell <paramref name="spellId"/>'s button.</summary>
        public static TextKey Spell(string spellId)
        {
            int i = Array.IndexOf(SpellIds, spellId);
            return i >= 0 ? OriginalText.Id(814 + i) : TextKey.Ui("spell-" + spellId);
        }

        /// <summary>The tooltip of building <paramref name="buildingId"/>'s button.</summary>
        public static TextKey Building(string buildingId)
        {
            int i = Array.IndexOf(BuildingIds, buildingId);
            return i >= 0 ? OriginalText.Id(768 + i) : TextKey.Ui("building-" + buildingId);
        }

        /// <summary>
        /// The tooltip of the followers page cell of row <paramref name="row"/> (<c>hud.json</c> row name; a vehicle row in the
        /// singular is accepted) and a type of role <paramref name="role"/> (<paramref name="unitId"/> names a type the original
        /// has not); <paramref name="anyType"/>: the row's header cell (all types).
        /// </summary>
        public static TextKey Follower(string row, bool anyType, UnitRole role, string unitId)
        {
            int r = Array.IndexOf(Rows, row);
            if (r < 0)
            {
                r = Array.IndexOf(Rows, row + "s");
            }

            int column = anyType ? 0 : Column(role);
            if (r >= 0 && column >= 0)
            {
                return OriginalText.Id(RowFirst[r] + column);
            }

            return TextKey.Ui("follower-" + row + "-" + (anyType ? "all" : unitId));
        }

        private static int Column(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Brave: return 1;
                case UnitRole.Warrior: return 2;
                case UnitRole.Firewarrior: return 3;
                case UnitRole.Preacher: return 4;
                case UnitRole.Spy: return 5;
                default: return -1;
            }
        }
    }
}
