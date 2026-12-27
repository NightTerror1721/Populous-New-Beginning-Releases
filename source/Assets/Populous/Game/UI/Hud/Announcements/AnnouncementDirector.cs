using System;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// Runs the HUD announcements at the original's design rate (the 1.5 does not, so it plays them 3× too fast): fixed steps
    /// of 50 ms of real time, the views drawing between the last two steps by <see cref="Alpha"/>.
    /// </summary>
    public sealed class AnnouncementDirector : IAnnounceEffects
    {
        /// <summary>Steps a second.</summary>
        public const int StepsPerSecond = 20;

        /// <summary>Most steps caught up in one frame (a longer hitch drops the rest).</summary>
        public const int MaxStepsPerFrame = 3;

        private const double StepSeconds = 1.0 / StepsPerSecond;

        private readonly IAnnounceAnchors _anchors;
        private readonly IAnnounceArt _art;
        private double _accumulator;

        /// <summary>A director.</summary>
        public AnnouncementDirector(IAnnounceHost host, IAnnounceAnchors anchors, IAnnounceArt art, uint seed)
        {
            _art = art ?? throw new ArgumentNullException(nameof(art));
            Host = host ?? throw new ArgumentNullException(nameof(host));
            _anchors = anchors ?? throw new ArgumentNullException(nameof(anchors));
            var random = new AnnounceRandom(seed);
            Sparkles = new SparkleSequence(random, this);
            SpellIcon = new SpellIconSequence(this);
            Building = new BuildingSequence(random, this);
        }

        /// <inheritdoc />
        public IAnnounceHost Host { get; }

        /// <summary>The sparkles.</summary>
        public SparkleSequence Sparkles { get; }

        /// <summary>The spell icon.</summary>
        public SpellIconSequence SpellIcon { get; }

        /// <summary>The building model.</summary>
        public BuildingSequence Building { get; }

        /// <summary>The button rings.</summary>
        public ButtonRings ButtonRings { get; } = new ButtonRings();

        /// <summary>The twinkle.</summary>
        public AnnounceTwinkle Twinkle { get; } = new AnnounceTwinkle();

        /// <summary>The local tribe (raw 1 … 8).</summary>
        public int LocalTribe { get; set; }

        /// <summary>Fraction of the next step done, for drawing between the last two.</summary>
        public float Alpha => (float)(_accumulator / StepSeconds);

        /// <summary>A sequence runs (the original forces its frame rate then).</summary>
        public bool Running => Sparkles.Active || SpellIcon.Active || Building.Active;

        /// <summary>Anything to draw.</summary>
        public bool Visible => Running || ButtonRings.Active || Twinkle.Active;

        /// <summary>The 3D view is darkened.</summary>
        public bool Dim => (Sparkles.Active && Sparkles.Dim) || (Building.Active && Building.Dim) || SpellIcon.Active;

        /// <inheritdoc />
        public bool RingsRunning => ButtonRings.Active;

        /// <summary>A found reward of the local tribe, landing <paramref name="token"/>.</summary>
        public void Reward(AnnounceRewardKind kind, int definition, Vector2Int? origin, ulong token)
        {
            Layout();
            Vector2Int from = origin ?? _anchors.OffScreenOrigin;
            switch (kind)
            {
                case AnnounceRewardKind.Spell when _anchors.TrySpellButton(definition, out Vector2Int button):
                    SpellIcon.Start(definition, from, button, token);
                    Sparkles.Start(AnnouncementScripts.Companion, from, Vector2Int.zero, LocalTribe, 0, 0);
                    return;
                case AnnounceRewardKind.Building when _anchors.TryBuildingButton(definition, out Vector2Int button):
                    Building.Start(definition, _art.TryBuildingModel(definition, LocalTribe, out AnnounceModel model) ? model : AnnounceModel.Empty,
                        from, button, token);
                    Sparkles.Start(AnnouncementScripts.Companion, from, Vector2Int.zero, LocalTribe, 0, 0);
                    return;
            }

            if (_anchors.TryShamanIcon(out Vector2Int shaman))
            {
                Sparkles.Start(origin.HasValue ? AnnouncementScripts.ManaOnScreen : AnnouncementScripts.ManaOffScreen, from, shaman, LocalTribe, 0, 0,
                    token);
            }
        }

        /// <summary>
        /// A shaman's death has finished. Nothing when the killer is none or her own tribe.
        /// </summary>
        public void ShamanDeath(int victim, int killer)
        {
            if (victim <= 0 || killer <= 0 || victim == killer)
            {
                return;
            }

            Layout();
            if (victim == LocalTribe || killer == LocalTribe)
            {
                int other = victim == LocalTribe ? killer : victim;
                if (!_anchors.TryShamanIcon(out Vector2Int shaman) || !_anchors.TryTribeIcon(other, out Vector2Int icon))
                {
                    return;
                }

                Host.PlaySound(victim == LocalTribe ? AnnounceSounds.ShamanDied : AnnounceSounds.ShamanKilled);
                if (victim == LocalTribe)
                {
                    Sparkles.Start(AnnouncementScripts.ShamanDeathLocal, shaman, icon, LocalTribe, victim, killer);
                }
                else
                {
                    Sparkles.Start(AnnouncementScripts.ShamanDeathLocal, icon, shaman, LocalTribe, victim, killer);
                }

                return;
            }

            if (_anchors.TryTribeIcon(victim, out Vector2Int from) && _anchors.TryTribeIcon(killer, out Vector2Int to))
            {
                Sparkles.Start(AnnouncementScripts.ShamanDeathOthers, from, to, LocalTribe, victim, killer);
            }
        }

        /// <summary>The skip key: sparkles and spell icon go straight to their button; the building cannot be skipped.</summary>
        public void Skip()
        {
            Sparkles.Skip();
            SpellIcon.Skip();
        }

        /// <summary>Ends everything (level end).</summary>
        public void Clear()
        {
            Sparkles.Clear();
            SpellIcon.Clear();
            Building.Clear();
            ButtonRings.Clear();
            Twinkle.Clear();
            _accumulator = 0;
        }

        /// <summary>
        /// Advances by <paramref name="seconds"/> of real time; nothing moves while <paramref name="paused"/> (still drawn).
        /// </summary>
        public void Advance(double seconds, bool paused)
        {
            if (paused || !Visible)
            {
                _accumulator = paused ? _accumulator : 0;
                return;
            }

            _accumulator += Math.Max(0, seconds);
            int steps = 0;
            while (_accumulator >= StepSeconds && steps < MaxStepsPerFrame)
            {
                _accumulator -= StepSeconds;
                Step();
                steps++;
            }

            if (_accumulator >= StepSeconds)
            {
                _accumulator = 0; // a long hitch: drop the rest rather than rush
            }
        }

        /// <summary>One step of everything.</summary>
        public void Step()
        {
            Layout();
            ButtonRings.Step();
            Twinkle.Step();
            Sparkles.Step();
            Building.Step();
            SpellIcon.Step();
        }

        /// <inheritdoc />
        public void Rings(Vector2Int at) => ButtonRings.Start(at);

        /// <inheritdoc />
        void IAnnounceEffects.Twinkle(Vector2Int at, int steps) => Twinkle.Start(at, steps);

        private void Layout()
        {
            RectInt view = _anchors.View;
            Sparkles.View = view;
            Sparkles.Screen = _anchors.Screen;
            SpellIcon.View = view;
            Building.View = view;
        }
    }
}
