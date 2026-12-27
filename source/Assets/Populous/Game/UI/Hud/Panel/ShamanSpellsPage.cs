using System;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.UI.Hud.Spectator;

namespace Populous.UI.Hud.Panel
{
    /// <summary>
    /// Opens the panel's spells page when the player, with nobody selected, selects the shaman alone (silent). Going from other
    /// people to the shaman leaves the page as it is.
    /// </summary>
    public sealed class ShamanSpellsPage : IHudPresenter
    {
        /// <summary>The page's id in <c>hud.json</c>.</summary>
        public const string PageId = "spells";

        private readonly Action _open;
        private HudContext _context;
        private int _seenVersion;
        private int _seenCount;

        /// <summary>Calls <paramref name="open"/> each time the page must open.</summary>
        public ShamanSpellsPage(Action open) => _open = open ?? throw new ArgumentNullException(nameof(open));

        /// <summary>The spectator's strip: nothing opens while it is active, the selection is the AI's (null: none).</summary>
        public SpectatorTribeBar Strip { get; set; }

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            IWorldView view = context?.World?.View;
            if (view != null)
            {
                See(view, context.World.LocalTribe); // what a loaded match has selected opens nothing
            }
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            IWorldView view = _context?.World?.View;
            if (view == null)
            {
                return;
            }

            TribeId tribe = _context.World.LocalTribe;
            if (view.Selection.VersionOf(tribe) == _seenVersion)
            {
                return;
            }

            int before = _seenCount;
            See(view, tribe);
            if (before == 0 && _seenCount == 1 && (Strip == null || !Strip.Active) && view.Selection.IsSelected(view.ShamanLife.ShamanOf(tribe)))
            {
                _open();
            }
        }

        /// <inheritdoc/>
        public void Unbind() => _context = null;

        private void See(IWorldView view, TribeId tribe)
        {
            _seenVersion = view.Selection.VersionOf(tribe);
            _seenCount = view.Selection.CountOf(tribe);
        }
    }
}
