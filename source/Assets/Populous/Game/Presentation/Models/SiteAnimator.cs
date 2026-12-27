using System;
using Populous.Data.Appearance;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The keyframes one worship site's model shows, run as the original runs a scenery's morph: its frame counter (one frame a
    /// tick: draw type 4 adds 4 a tick, frame = counter &gt;&gt; 2) goes on unless the look stops it; a state's rule
    /// (<see cref="SiteLookDefinition"/>, applied when the state changes) holds a frame (in the original: only when nothing
    /// holds or plays to one yet), plays to one (in the original: on until the frame before it, then it holds it) or loops. A
    /// site no trigger watches is never told and loops. The vault's door instead morphs from the keyframe it shows to the next
    /// state's over the door's frames; a change seen first shows its keyframe at once. Presentation only: no allocation.
    /// </summary>
    public sealed class SiteAnimator
    {
        private double _counter;
        private bool _stopped;  // holds a frame or plays to one
        private bool _playing;  // plays to _target
        private int _target;
        private int _state = -1;
        private int _doorFrom = -1;
        private int _doorTo = -1;
        private double _doorCounter;

        /// <summary>The state last applied (−1: none yet).</summary>
        public int State => _state;

        /// <summary>The binding's choice the state shows.</summary>
        public int Choice { get; private set; }

        /// <summary>True while the counter stands (a frame held).</summary>
        public bool IsHolding => _stopped && !_playing;

        /// <summary>The counter, in frames (fractional).</summary>
        public double Counter => _counter;

        /// <summary>Back to a new site's: looping from frame 0, no state, no door.</summary>
        public void Reset()
        {
            _counter = 0;
            _stopped = false;
            _playing = false;
            _target = 0;
            _state = -1;
            _doorFrom = -1;
            _doorTo = -1;
            _doorCounter = 0;
            Choice = 0;
        }

        /// <summary>Applies <paramref name="look"/>'s rule for <paramref name="state"/> when the state changed.</summary>
        public void SetState(SiteLookDefinition look, int state)
        {
            if (state == _state || look == null)
            {
                return;
            }

            _state = state;
            SiteFrameRule rule = look.RuleOf(state);
            if (!rule.IsSet)
            {
                return;
            }

            Choice = rule.Choice;
            switch (rule.Animation)
            {
                case SiteAnimation.Hold:
                    if (!_stopped)
                    {
                        _target = rule.Frame;
                        _stopped = true;
                        _playing = false;
                    }

                    break;
                case SiteAnimation.PlayTo:
                    _target = rule.Frame;
                    _stopped = true;
                    _playing = true;
                    break;
                case SiteAnimation.Loop:
                    _stopped = false;
                    _playing = false;
                    break;
            }
        }

        /// <summary>
        /// Runs <paramref name="ticks"/> animation ticks over <paramref name="frames"/> and gives the frame drawn: its
        /// keyframe, the next one and the part of the way (0 while held). True when a loop just reached the first frame of
        /// keyframe 1, where the original plays the look's sound (in the original: once a loop, not while held).
        /// </summary>
        public bool Advance(double ticks, ModelFrames frames, out int key, out int next, out float part)
        {
            int total = Math.Max(1, frames.TotalFrames);
            bool sound = false;
            if (_stopped && (_target < 0 || _target >= total || (_playing && _target < 1)))
            {
                // A frame the model does not have (mod data): the last one, held at once.
                _target = Math.Min(Math.Max(0, _target), total - 1);
                _playing = false;
            }

            if (!IsHolding && ticks > 0)
            {
                double before = _counter;
                double after = before + ticks;
                if (_playing && Reaches(Math.Floor(before), after, _target - 1, total))
                {
                    // On (or past) the frame before the target: it stops there; drawn from now on, the target.
                    after = Math.Max(before, Unwrapped(Math.Floor(before), _target - 1, total));
                    _playing = false;
                }
                else if (!_stopped && frames.Count > 1 && before != frames.Steps(0) && Reaches(before, after, frames.Steps(0), total))
                {
                    sound = true;
                }

                _counter = after % total;
            }

            double frame = IsHolding ? _target : _counter;
            int whole = (int)Math.Floor(frame);
            key = frames.KeyframeOf(whole, out int step, out int of);
            next = (key + 1) % frames.Count;
            part = IsHolding || of <= 0 ? (float)step / Math.Max(1, of) : (float)Math.Min(1.0, (step + (frame - whole)) / of);
            return sound;
        }

        /// <summary>
        /// The door shows keyframe <paramref name="keyframe"/> (<paramref name="snap"/>: at once, the original's model set when
        /// the state comes); a new one morphs there from the keyframe shown over <paramref name="door"/>'s frames.
        /// </summary>
        public void SetDoor(in SiteDoorFrames door, int keyframe, bool snap)
        {
            if (_doorTo < 0)
            {
                _doorFrom = keyframe;
                _doorTo = keyframe;
                _doorCounter = door.Frames;
                return;
            }

            if (keyframe != _doorTo)
            {
                if (keyframe == _doorFrom && _doorCounter < door.Frames)
                {
                    // Back before the morph ended: it turns round from where it is.
                    _doorCounter = door.Frames - _doorCounter;
                }
                else
                {
                    _doorCounter = 0;
                }

                _doorFrom = _doorTo;
                _doorTo = keyframe;
            }

            if (snap)
            {
                _doorCounter = door.Frames;
            }
        }

        /// <summary>Runs <paramref name="ticks"/> of the door's morph: the keyframes it is between and the part of the way.</summary>
        public void AdvanceDoor(double ticks, in SiteDoorFrames door, out int from, out int to, out float part)
        {
            if (ticks > 0)
            {
                _doorCounter = Math.Min(door.Frames, _doorCounter + ticks);
            }

            from = Math.Max(0, _doorFrom);
            to = Math.Max(0, _doorTo);
            part = door.Frames > 0 ? (float)(_doorCounter / door.Frames) : 1f;
        }

        // Whether the counter going from before to after (not wrapped yet) comes to the start of frame f.
        private static bool Reaches(double before, double after, int frame, int total)
        {
            if (frame < 0 || frame >= total)
            {
                return false;
            }

            double at = Unwrapped(before, frame, total);
            return at <= after;
        }

        // The first counter value at or after before where frame f starts.
        private static double Unwrapped(double before, int frame, int total)
        {
            double at = Math.Floor(before / total) * total + frame;
            return at < before ? at + total : at;
        }
    }
}
