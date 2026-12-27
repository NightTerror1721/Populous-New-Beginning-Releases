using System;
using Populous.App.Matches;
using Populous.Core.Serialization;
using Populous.UI.Hud.Panel;

namespace Populous.App.Saving
{
    /// <summary>
    /// The HUD part of a save (plan F17.3 §3.4 H, S.7): the side panel comes back on the page and strips it showed. The scanner
    /// and the selection are not kept (the selection is gone after a load as the original; the scanner has no mode of its own).
    /// </summary>
    public sealed class HudSavePart : IMatchSavePart
    {
        /// <summary>Part id in the save.</summary>
        public const string Id = "hud";

        /// <summary>Most pages a save may list.</summary>
        public const int MaxPages = 64;

        private const ushort Version = 1;

        private readonly Func<HudPanelState> _get;
        private readonly Action<HudPanelState> _set;

        /// <summary>A part reading the panel with <paramref name="get"/> and showing a state with <paramref name="set"/>.</summary>
        public HudSavePart(Func<HudPanelState> get, Action<HudPanelState> set)
        {
            _get = get ?? throw new ArgumentNullException(nameof(get));
            _set = set ?? throw new ArgumentNullException(nameof(set));
        }

        /// <summary>A part for <paramref name="panel"/>.</summary>
        public static HudSavePart For(SidePanelPresenter panel) => new HudSavePart(() => StateOf(panel), s => Apply(panel, s));

        /// <inheritdoc/>
        public string PartId => Id;

        /// <inheritdoc/>
        public byte[] Save()
        {
            HudPanelState state = _get();
            int[] strips = state.Strips ?? Array.Empty<int>();
            var writer = new StateWriter(16 + (4 * strips.Length));
            writer.BeginBlock(Id, Version);
            writer.Add(state.Page);
            writer.Add(strips.Length);
            for (int i = 0; i < strips.Length; i++)
            {
                writer.Add(strips[i]);
            }

            writer.EndBlock();
            return writer.ToArray();
        }

        /// <inheritdoc/>
        public void Load(ReadOnlySpan<byte> data)
        {
            var reader = new StateReader(data.ToArray());
            reader.EnterBlock(Id, Version);
            int page = reader.ReadInt();
            int count = reader.ReadInt();
            if (page < 0 || page >= MaxPages || count < 0 || count > MaxPages)
            {
                throw new StateFormatException("hud: page " + page + " of " + count);
            }

            var strips = new int[count];
            for (int i = 0; i < count; i++)
            {
                strips[i] = reader.ReadInt();
                if (strips[i] < 0 || strips[i] > 1024)
                {
                    throw new StateFormatException("hud: strip " + strips[i] + " on page " + i);
                }
            }

            reader.LeaveBlock();
            _set(new HudPanelState { Page = page, Strips = strips });
        }

        private static HudPanelState StateOf(SidePanelPresenter panel)
        {
            var strips = new int[panel.Pages.Count];
            for (int i = 0; i < strips.Length; i++)
            {
                strips[i] = panel.Pages[i].Current;
            }

            return new HudPanelState { Page = panel.Current, Strips = strips };
        }

        // Another HUD layout (a mod) may have fewer pages: what does not exist is left as it is.
        private static void Apply(SidePanelPresenter panel, HudPanelState state)
        {
            if (state.Page < panel.Pages.Count)
            {
                panel.Show(state.Page);
            }

            for (int i = 0; state.Strips != null && i < state.Strips.Length && i < panel.Pages.Count; i++)
            {
                panel.Pages[i].ShowPage(state.Strips[i]);
            }
        }
    }
}
