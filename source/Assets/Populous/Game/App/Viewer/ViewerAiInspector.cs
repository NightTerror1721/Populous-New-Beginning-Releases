using System;
using Populous.AI;
using Populous.AI.Inspection;
using Populous.Core.Identity;
using Populous.Data.AI;
using Populous.Presentation.Diagnostics;
using Populous.UI.Inspection;
using Populous.UI.Text;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The viewer's AI inspector (F6; spectator and normal match): an <see cref="AiInspectorSession"/> drawn by the generic
    /// <see cref="InspectorView"/>. It is the session's host: observing a tribe goes through the viewer (camera, controller,
    /// overlay follow), the map overlay is the viewer's <see cref="AiDebugOverlay"/>, copies go to the system clipboard and
    /// keys are translated from the HUD's text source.
    /// </summary>
    internal sealed class ViewerAiInspector : IAiInspectorHost
    {
        private const string TitleKey = "ai.insp.title";

        private readonly AiInspectorSession _session;
        private readonly InspectorView _view;
        private readonly Action<TribeId> _observe;
        private readonly Func<AiDebugOverlay> _overlay;
        private readonly Func<ITextSource> _text;
        private ITextSource _boundText;

        /// <summary>
        /// An inspector on <paramref name="owner"/> reading <paramref name="catalog"/>; <paramref name="observe"/> makes a tribe
        /// the observed one, <paramref name="overlay"/> gives the map overlay (null while no map shows) and
        /// <paramref name="text"/> the texts (null until the HUD exists).
        /// </summary>
        public ViewerAiInspector(GameObject owner, AiInspectorCatalog catalog, Action<TribeId> observe, Func<AiDebugOverlay> overlay,
            Func<ITextSource> text)
        {
            _observe = observe ?? throw new ArgumentNullException(nameof(observe));
            _overlay = overlay ?? throw new ArgumentNullException(nameof(overlay));
            _text = text ?? throw new ArgumentNullException(nameof(text));
            _session = new AiInspectorSession(new AiInspector(catalog), this);
            _view = owner.AddComponent<InspectorView>();
            _view.Bind(_session, null, TitleKey);
        }

        /// <summary>True while asked to show.</summary>
        public bool Visible
        {
            get => _view.Visible;
            set => _view.Visible = value;
        }

        /// <summary>True while on screen.</summary>
        public bool Showing => _view.Showing;

        /// <summary>True while a field of the panel has the keyboard.</summary>
        public bool Typing => _view.Typing;

        /// <summary>Gap to the screen's right edge, in pixels.</summary>
        public float RightInset
        {
            get => _view.RightInset;
            set => _view.RightInset = value;
        }

        /// <summary>True when <paramref name="position"/> (pixels, origin bottom-left) is over the panel.</summary>
        public bool Contains(Vector2 position) => _view.Contains(position);

        /// <summary>The AI of the match on screen (null: none) and the observed tribe.</summary>
        public void Bind(AiSystem ai, TribeId tribe)
        {
            _session.Bind(ai, tribe);
            Observe(tribe);
        }

        /// <summary>Makes <paramref name="tribe"/> the observed tribe (the overlay follows it when it has an AI).</summary>
        public void Observe(TribeId tribe)
        {
            _session.Observe(tribe);
            AiDebugOverlay overlay = _overlay();
            if (overlay != null && _session.IsAvailable)
            {
                overlay.Tribe = tribe;
            }

            BindText();
            _view.Refresh();
        }

        /// <summary>Picks up the HUD's text source once it exists (call each frame; cheap).</summary>
        public void BindText()
        {
            ITextSource text = _text();
            if (!ReferenceEquals(text, _boundText))
            {
                _boundText = text;
                _view.Bind(_session, text, TitleKey);
            }
        }

        // The viewer may decline (its own tribe, no match): the panel and the overlay follow the pick anyway.
        void IAiInspectorHost.Observe(TribeId tribe)
        {
            _observe(tribe);
            Observe(tribe);
        }

        bool IAiInspectorHost.HasOverlay => _overlay() != null;

        int IAiInspectorHost.OverlayMode
        {
            get => _overlay() is AiDebugOverlay overlay ? (int)overlay.Show : 0;
            set
            {
                if (_overlay() is AiDebugOverlay overlay)
                {
                    overlay.Show = (AiDebugOverlay.Mode)value;
                    overlay.Tribe = _session.Tribe;
                }
            }
        }

        int IAiInspectorHost.OverlayLayer
        {
            get => _overlay() is AiDebugOverlay overlay ? overlay.Layer : -1;
            set
            {
                if (_overlay() is AiDebugOverlay overlay)
                {
                    overlay.Layer = value;
                }
            }
        }

        void IAiInspectorHost.Copy(string text) => GUIUtility.systemCopyBuffer = text ?? string.Empty;

        string IAiInspectorHost.Translate(string key) => _boundText != null ? _boundText.Get(TextKey.Ui(key)) : key;
    }
}
