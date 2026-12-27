using System.Collections.Generic;
using System.Globalization;
using Populous.Data.Skirmish;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The victory gargoyle on the skirmish screen's Rules tab (plan F19.6 §9.4): on / off, worship minutes at the full rate,
    /// people for the full rate, and the distance spread of the site the builder finds (0 % = exactly equidistant).
    /// </summary>
    public sealed partial class SkirmishScreen
    {
        private static readonly List<string> GargoyleMinutes = MinuteChoices();

        private void RegisterGargoyle(SettingBinding b, ActionRegistry a)
        {
            b.RegisterBool("skirmish.gargoyle", () => _draft?.VictoryGargoyle != null,
                v => Edit(() => _draft.VictoryGargoyle = v ? _draft.VictoryGargoyle ?? VictoryGargoyle.Default : null));
            b.RegisterChoice("skirmish.gargoyle.minutes",
                () => (_draft?.VictoryGargoyle ?? VictoryGargoyle.Default).Minutes.ToString(CultureInfo.InvariantCulture),
                v => Edit(() => _draft.VictoryGargoyle = Gargoyle().WithMinutes(int.Parse(v, CultureInfo.InvariantCulture))),
                () => GargoyleMinutes);
            b.RegisterInt("skirmish.gargoyle.people", () => (_draft?.VictoryGargoyle ?? VictoryGargoyle.Default).People,
                v => Edit(() => _draft.VictoryGargoyle = Gargoyle().WithPeople(v)));
            b.RegisterText("skirmish.gargoyle.spread", GargoyleSpreadText);
            a.RegisterCondition("skirmish.gargoyleOn", arg => _draft?.VictoryGargoyle != null);
        }

        private VictoryGargoyle Gargoyle() => _draft.VictoryGargoyle ?? VictoryGargoyle.Default;

        private string GargoyleSpreadText()
        {
            if (_draft?.VictoryGargoyle == null)
            {
                return string.Empty;
            }

            EnsureFit();
            if (_gargoyleSpread == SkirmishBuild.NoGargoyle && !_gargoyleMissing)
            {
                return string.Empty; // not known yet: the map is still being drawn or the setup is incomplete
            }

            return _gargoyleMissing
                ? Text("ui.skirmish.issue.GargoyleNoSite", "The victory gargoyle finds no room")
                : string.Format(CultureInfo.InvariantCulture, Text("ui.skirmish.gargoyleSpread", "Distance difference between players: {0} %"),
                    _gargoyleSpread);
        }

        private static List<string> MinuteChoices()
        {
            var list = new List<string>(VictoryGargoyle.MinuteChoices.Length);
            foreach (int m in VictoryGargoyle.MinuteChoices)
            {
                list.Add(m.ToString(CultureInfo.InvariantCulture));
            }

            return list;
        }
    }
}
