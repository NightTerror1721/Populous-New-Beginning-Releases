using System.Globalization;
using System.Text;
using Populous.UI.Menus;

namespace Populous.App.Flow
{
    /// <summary>
    /// Data of the <c>menuTest</c> screen (plan F13.9a "done when"): every widget kind bound to throw-away values, a long text
    /// and 1,000 table rows, to try the framework by mouse and keys (<c>menu.open menuTest</c> in the console).
    /// </summary>
    internal sealed class MenuTestScreen
    {
        private int _slider = 50;
        private bool _toggle = true;
        private string _choice = "b";
        private string _drop = "two";

        private static readonly string[] Choices = { "a", "b", "c" };
        private static readonly string[] Drops = { "one", "two", "three", "four" };

        /// <summary>Binds the screen's values and actions on <paramref name="host"/> (they live as long as this object).</summary>
        public void Register(ScreenHost host)
        {
            SettingBinding b = host.Binding;
            b.RegisterInt("test.slider", () => _slider, v => _slider = v);
            b.RegisterBool("test.toggle", () => _toggle, v => _toggle = v);
            b.RegisterChoice("test.choice", () => _choice, v => _choice = v, () => Choices);
            b.RegisterChoice("test.dropdown", () => _drop, v => _drop = v, () => Drops);
            var text = new StringBuilder();
            for (int i = 1; i <= 40; i++)
            {
                text.Append("LINE ").Append(i.ToString(CultureInfo.InvariantCulture)).Append(" OF A LONG TEXT THAT SCROLLS INSIDE ITS BOX.\n");
            }

            string longText = text.ToString();
            b.RegisterText("test.text", () => longText);
            b.RegisterText("test.value", () => "SLIDER " + _slider + "  TOGGLE " + (_toggle ? "ON" : "OFF") + "  " + _choice + " / " + _drop);
            b.RegisterRows("test.rows", new Rows());
            host.Actions.Register("test.pick", (c, arg) => _choice = Choices[(int.Parse(arg, CultureInfo.InvariantCulture) % Choices.Length)]);
        }

        private sealed class Rows : IMenuRows
        {
            public int Count => 1000;

            public int Version => 1;

            public string Cell(int row, string column)
            {
                switch (column)
                {
                    case "id":
                        return row.ToString(CultureInfo.InvariantCulture);
                    case "name":
                        return "ROW " + (row + 1).ToString(CultureInfo.InvariantCulture);
                    case "value":
                        return ((row * 37) % 1000).ToString(CultureInfo.InvariantCulture);
                    default:
                        return (row % 8).ToString(CultureInfo.InvariantCulture);
                }
            }
        }
    }
}
