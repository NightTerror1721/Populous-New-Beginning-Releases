using System;
using Populous.Conversion.Pack;

namespace Populous.Conversion.Install
{
    /// <summary>
    /// The way from no pack to a pack (plan F18.5.5): the copy → the 1.5's notice, when the copy lacks it → the import → the
    /// game. It decides; the screen draws <see cref="Page"/> and passes on what the player presses.
    /// </summary>
    public sealed class FirstStart
    {
        private readonly PackBuilder _builder;
        private readonly string _root;
        private readonly Func<InstallCopy> _find;
        private readonly GameSupplement _supplement;
        private string _chosen;

        /// <summary>A start that writes under <paramref name="root"/>; <paramref name="find"/> looks for a copy in the usual places.</summary>
        public FirstStart(PackBuilder builder, string root, Func<InstallCopy> find, GameSupplement supplement)
        {
            _builder = builder ?? throw new ArgumentNullException(nameof(builder));
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _find = find ?? throw new ArgumentNullException(nameof(find));
            _supplement = supplement;
            Look();
        }

        /// <summary>What to show.</summary>
        public FirstStartPage Page { get; private set; }

        /// <summary>The copy found or chosen, usable or not; null when none was found.</summary>
        public InstallCopy Copy { get; private set; }

        /// <summary>The import on its way, or the one that failed.</summary>
        public OriginalImport Import { get; private set; }

        /// <summary>True when the player can go on with <see cref="Copy"/>.</summary>
        public bool CanImport => Copy != null && Copy.IsComplete;

        /// <summary>Looks again: at the folder the player chose, or in the usual places.</summary>
        public void Look()
        {
            Copy = _chosen != null ? InstallLocator.At(_chosen) : _find();
            if (Page == FirstStartPage.Unpatched && CanImport && Copy.Report.HasPatch15)
            {
                Start();
                return;
            }

            if (Page != FirstStartPage.Unpatched || !CanImport)
            {
                Page = FirstStartPage.Copy;
            }
        }

        /// <summary>Takes the copy in, inside or above <paramref name="folder"/>.</summary>
        public void Choose(string folder)
        {
            _chosen = folder ?? throw new ArgumentNullException(nameof(folder));
            Page = FirstStartPage.Copy;
            Look();
        }

        /// <summary>Imports <see cref="Copy"/>, after the notice when it has no 1.5.</summary>
        public void Continue()
        {
            if (!CanImport || Page == FirstStartPage.Importing)
            {
                return;
            }

            if (Page == FirstStartPage.Copy && !Copy.Report.HasPatch15)
            {
                Page = FirstStartPage.Unpatched;
                return;
            }

            Start();
        }

        /// <summary>One page back: stops the import, closes the notice or the error, or leaves everything as it was.</summary>
        public void Back()
        {
            switch (Page)
            {
                case FirstStartPage.Importing:
                    Import.Cancel(); // the page changes when it has stopped
                    break;
                case FirstStartPage.Unpatched:
                case FirstStartPage.Failed:
                    Page = FirstStartPage.Copy;
                    break;
                case FirstStartPage.Copy:
                    Page = FirstStartPage.Left;
                    break;
            }
        }

        /// <summary>Follows the import; once a frame.</summary>
        public void Update()
        {
            if (Page != FirstStartPage.Importing || !Import.IsDone)
            {
                return;
            }

            if (Import.IsCancelled)
            {
                Page = FirstStartPage.Copy;
            }
            else
            {
                Page = Import.Error == null ? FirstStartPage.Finished : FirstStartPage.Failed;
            }
        }

        private void Start()
        {
            Import = OriginalImport.Start(_builder, _root, Copy, _supplement);
            Page = FirstStartPage.Importing;
        }
    }
}
