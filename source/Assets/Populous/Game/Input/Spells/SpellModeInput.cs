using System;
using Populous.Core.Spatial;
using Populous.Input.Controls;
using Populous.Input.Players;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Input.Spells
{
    /// <summary>
    /// The player's side of cast mode: a left click casts at the thing under the pointer, else the ground (Ctrl stays in the
    /// mode, Alt only approaches); a right click leaves. A refusal shows the original's hint by the pointer for two seconds.
    /// </summary>
    public sealed class SpellModeInput
    {
        /// <summary>How long a hint stays, in seconds.</summary>
        public const double HintSeconds = 2.0;

        /// <summary>The hint when the tribe cannot pay.</summary>
        public const string NoManaHint = "You don't have enough mana for this spell";

        private readonly ControlsHost _controls;
        private readonly IPointerTargets _targets;
        private readonly Action<WorldCoord> _castOnGround;
        private string _hint;
        private double _hintUntil;

        /// <summary>Drives <paramref name="mode"/> from <paramref name="controls"/>, on the ground of <paramref name="targets"/>.</summary>
        /// <param name="castOnGround">Called when a cast hit no thing (the destination sparkle); may be null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="mode"/>, <paramref name="controls"/> or <paramref name="targets"/> is null.</exception>
        public SpellModeInput(SpellModeController mode, ControlsHost controls, IPointerTargets targets, Action<WorldCoord> castOnGround)
        {
            Mode = mode ?? throw new ArgumentNullException(nameof(mode));
            _controls = controls ?? throw new ArgumentNullException(nameof(controls));
            _targets = targets ?? throw new ArgumentNullException(nameof(targets));
            _castOnGround = castOnGround;
        }

        /// <summary>The cast mode it drives.</summary>
        public SpellModeController Mode { get; }

        /// <summary>Where the pointer was when the hint showed (screen pixels, origin bottom-left).</summary>
        public Vector2 HintPointer { get; private set; }

        /// <summary>The hint to show at <paramref name="now"/> (unscaled seconds), or null.</summary>
        public string HintAt(double now) => _hint != null && now < _hintUntil ? _hint : null;

        /// <summary>One frame in cast mode with the pointer at <paramref name="position"/> over <paramref name="target"/> (none: the ground).</summary>
        public void Update(Vector2 position, EntityId target, bool primaryPressed, bool secondaryPressed, double now)
        {
            if (secondaryPressed)
            {
                Mode.Cancel();
                return;
            }

            if (!primaryPressed || !_targets.TryGround(position, out WorldCoord ground))
            {
                return;
            }

            ModifierKeys modifiers = _controls.Modifiers;
            switch (Mode.Cast(ground, target, (modifiers & ModifierKeys.Ctrl) != 0, (modifiers & ModifierKeys.Alt) != 0))
            {
                case SpellCastResult.Sent:
                    if (target.IsNone)
                    {
                        _castOnGround?.Invoke(ground); // the destination sparkle (effect 7, 0x3d) when no thing was hit
                    }

                    break;
                case SpellCastResult.CannotPay:
                    _hint = NoManaHint;
                    _hintUntil = now + HintSeconds;
                    HintPointer = position;
                    break;
            }
        }
    }
}
