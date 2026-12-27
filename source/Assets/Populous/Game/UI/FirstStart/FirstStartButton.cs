using System;

namespace Populous.UI.FirstStart
{
    /// <summary>A button of <see cref="FirstStartView"/>.</summary>
    public readonly struct FirstStartButton
    {
        /// <summary>A button that says <paramref name="text"/>.</summary>
        public FirstStartButton(string text, Action press)
        {
            Text = text;
            Press = press ?? throw new ArgumentNullException(nameof(press));
        }

        /// <summary>What it says.</summary>
        public string Text { get; }

        /// <summary>What it does.</summary>
        public Action Press { get; }
    }
}
