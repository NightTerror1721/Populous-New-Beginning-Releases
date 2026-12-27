using System;
using Populous.Audio.Director;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;
using Populous.Simulation.Events;

namespace Populous.App.Matches
{
    /// <summary>
    /// What the player sees and hears when a tribe falls and when the level ends, on real time so it is never sped up: each
    /// defeat (event 720, after the first 32 updates) flashes the sky in the tribe's colour for 19 frames of 1/40 s, half and
    /// solid by turns, with a thunder on the 4th and the 20th; the local tribe's end (720 for it: lost, 723 for it: won) glides
    /// the camera to the site of the tribe that fell (its own when lost) and holds the world's input until it gets there; a win
    /// cheers; the banner blinks until the summary opens. Presentation only: the simulation never sees it.
    /// </summary>
    public sealed class MatchEndSequence : ISimEventListener
    {
        // A frame boundary reached in floating point (3 × 1/40 s · 40 = 2.9999…) counts as reached.
        private const double Epsilon = 1e-6;

        private readonly TribeId _local;
        private readonly IEndSequenceOutput _output;
        private readonly EndSequenceRules _rules;
        private CosmeticRandom _random;
        private TribeId _flashTribe;
        private bool _flashing;
        private double _flashStart = double.NaN;
        private int _flashFrame;
        private long _lastDefeatTick = long.MinValue;
        private bool _lastDefeatHasSite;
        private WorldCoord _lastDefeatSite;
        private bool _panWanted;
        private bool _panStarted;
        private WorldCoord _panTarget;
        private double _endTime = double.NaN;
        private long _cheerFrame = -1;
        private double _lastCheer = double.NegativeInfinity;

        /// <summary>The sequence of <paramref name="local"/>'s match.</summary>
        public MatchEndSequence(TribeId local, IEndSequenceOutput output, EndSequenceRules rules = null, uint seed = 1)
        {
            _local = local;
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _rules = rules ?? new EndSequenceRules();
            _random = new CosmeticRandom(seed);
        }

        /// <summary>Ticks of one world update (the flash waits for <see cref="EndSequenceRules.FlashAfterUpdates"/> of them).</summary>
        public int TicksPerUpdate { get; set; } = 1;

        /// <summary>1 the local tribe won, −1 it lost, 0 still playing.</summary>
        public int Result { get; private set; }

        /// <summary>The tribe whose colour the sky shows now, or neutral.</summary>
        public TribeId FlashTribe => _flashing ? _flashTribe : default;

        /// <summary>True while the end camera has not reached its site: the world's mouse and keys wait.</summary>
        public bool HoldsInput => _panWanted || (_panStarted && _output.Panning);

        /// <inheritdoc/>
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            foreach (SimEvent e in events)
            {
                ushort kind = e.Kind.Value;
                if (kind == CombatEvents.TribeDefeated.Value)
                {
                    OnDefeated(e);
                }
                else if (kind == CombatEvents.TribeWon.Value && e.A == _local.Raw && Result == 0)
                {
                    Result = 1;
                    if (_lastDefeatTick == e.Tick && _lastDefeatHasSite)
                    {
                        WantPan(_lastDefeatSite);
                    }
                }
            }
        }

        /// <summary>
        /// Each frame at <paramref name="realTime"/> seconds: the flash and its thunders, the cheers, the end camera. Returns
        /// nothing; read <see cref="BannerVisible"/> and <see cref="PressVisible"/> for the texts.
        /// </summary>
        public void Tick(double realTime)
        {
            if (Result != 0 && double.IsNaN(_endTime))
            {
                _endTime = realTime;
            }

            TickFlash(realTime);
            TickCheers(realTime);
            if (_panWanted)
            {
                _panWanted = false;
                _panStarted = true;
                _output.PanTo(_panTarget);
            }
            else if (_panStarted && !_output.Panning)
            {
                _panStarted = false;
            }
        }

        /// <summary>The banner shows at <paramref name="realTime"/> (ended, summary closed, blink on).</summary>
        public bool BannerVisible(double realTime, bool summaryOpen) =>
            Result != 0 && !summaryOpen && Blink(realTime, _rules.BannerBlinkTurns);

        /// <summary>The summary's "Press Space Bar" shows at <paramref name="realTime"/>.</summary>
        public bool PressVisible(double realTime) => Result != 0 && Blink(realTime, _rules.PressBlinkTurns);

        /// <summary>Forgets the match (a new level).</summary>
        public void Reset()
        {
            if (_flashing)
            {
                _output.SetSkyFlash(_flashTribe, 0f);
            }

            _flashing = false;
            _flashStart = double.NaN;
            _lastDefeatTick = long.MinValue;
            _panWanted = _panStarted = false;
            _endTime = double.NaN;
            _cheerFrame = -1;
            _lastCheer = double.NegativeInfinity;
            Result = 0;
        }

        private void OnDefeated(in SimEvent e)
        {
            var tribe = TribeId.FromRaw((byte)e.A);
            bool hasSite = e.D != 0;
            var site = WorldCoord.FromUnits((int)e.B, (int)e.C);
            _lastDefeatTick = e.Tick;
            _lastDefeatHasSite = hasSite;
            _lastDefeatSite = site;
            if (e.Tick > (long)_rules.FlashAfterUpdates * Math.Max(1, TicksPerUpdate))
            {
                if (_flashing && _flashTribe != tribe)
                {
                    _output.SetSkyFlash(_flashTribe, 0f);
                }

                _flashTribe = tribe; // one counter in the original: the last tribe to fall
                _flashing = true;
                _flashStart = double.NaN;
                _flashFrame = 0;
            }

            if (tribe == _local && Result == 0)
            {
                Result = -1;
                if (hasSite)
                {
                    WantPan(site);
                }
            }
        }

        private void WantPan(WorldCoord point)
        {
            _panTarget = point;
            _panWanted = true;
        }

        // Frame k (1 …) after the defeat shows counter 20 − k: odd blends, even is solid; a thunder when it reaches 16 and 0.
        private void TickFlash(double realTime)
        {
            if (!_flashing)
            {
                return;
            }

            if (double.IsNaN(_flashStart))
            {
                _flashStart = realTime;
            }

            int frame = 1 + (int)Math.Floor((Math.Max(0.0, realTime - _flashStart) * _rules.FramesPerSecond) + Epsilon);
            bool thunder = false;
            for (int f = _flashFrame + 1; f <= Math.Min(frame, _rules.FlashFrames); f++)
            {
                thunder |= ((_rules.FlashFrames - f) & _rules.ThunderMask) == 0;
            }

            _flashFrame = Math.Max(_flashFrame, Math.Min(frame, _rules.FlashFrames));
            if (thunder)
            {
                _output.PlayFixed(_rules.ThunderSound);
            }

            int counter = _rules.FlashFrames - frame;
            if (counter <= 0)
            {
                _flashing = false;
                _output.SetSkyFlash(_flashTribe, 0f);
                return;
            }

            _output.SetSkyFlash(_flashTribe, (counter & 1) != 0 ? _rules.OddShare : _rules.EvenShare);
        }

        // One draw a frame of 1/40 s while won; the 250 ms refusal of a fixed sound spaces the roars.
        private void TickCheers(double realTime)
        {
            if (Result <= 0 || double.IsNaN(_endTime))
            {
                return;
            }

            long frame = (long)Math.Floor(((realTime - _endTime) * _rules.FramesPerSecond) + Epsilon);
            if (_cheerFrame < 0)
            {
                _cheerFrame = frame - 1;
            }

            bool cheer = false;
            for (long f = _cheerFrame + 1; f <= frame && f <= _cheerFrame + 8; f++)
            {
                cheer |= _random.Next(16) < _rules.CheerChanceOf16;
            }

            _cheerFrame = Math.Max(_cheerFrame, frame);
            if (cheer && (realTime - _lastCheer) * 1000.0 >= _rules.CheerSpacingMs)
            {
                _lastCheer = realTime;
                _output.PlayFixed(_rules.CheerSound);
            }
        }

        // On for n turns, off for n, from the end (the original counts its game turn: the phase is ours).
        private bool Blink(double realTime, int turns)
        {
            if (double.IsNaN(_endTime))
            {
                return true;
            }

            long turn = (long)Math.Floor((Math.Max(0.0, realTime - _endTime) * _rules.TurnsPerSecond) + Epsilon);
            return (turn / Math.Max(1, turns) & 1) == 0;
        }
    }
}
