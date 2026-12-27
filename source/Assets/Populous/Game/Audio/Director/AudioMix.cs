using System;
using Populous.Data.Audio;

namespace Populous.Audio.Director
{
    /// <summary>
    /// The five volume settings (plan F14.10, Q5: master, music, effects, voices, ambience; the interface follows effects) as
    /// gains per bus. A slider moves the level evenly in decibels (Krampus: a linear slider barely changes at the top and jumps
    /// at the bottom): 100 = 0 dB, each step of 1 = −<see cref="RangeDecibels"/>/100 dB, 0 = silent. Master and bus add in dB.
    /// The sounds' own 0 … 127 volumes stay linear like the original's. Pure.
    /// </summary>
    public readonly struct AudioMix
    {
        /// <summary>Quietest level, dB.</summary>
        public const float SilentDecibels = -80f;

        /// <summary>Decibels between slider 1 and 100 (≈ the range an ear finds even; 50 = −20 dB).</summary>
        public const float RangeDecibels = 40f;

        /// <summary>The sliders, 0 … 100.</summary>
        public readonly int Master;
        public readonly int Music;
        public readonly int Effects;
        public readonly int Voices;
        public readonly int Ambience;

        /// <summary>A mix.</summary>
        public AudioMix(int master, int music, int effects, int voices, int ambience)
        {
            Master = Clamp(master);
            Music = Clamp(music);
            Effects = Clamp(effects);
            Voices = Clamp(voices);
            Ambience = Clamp(ambience);
        }

        /// <summary>The gain 0 … 1 of <paramref name="bus"/>.</summary>
        public float Gain(SoundBus bus)
        {
            int level = bus switch
            {
                SoundBus.Voices => Voices,
                SoundBus.Ambience => Ambience,
                _ => Effects,
            };
            return Amplitude(Master) * Amplitude(level);
        }

        /// <summary>The music's gain 0 … 1.</summary>
        public float MusicGain => Amplitude(Master) * Amplitude(Music);

        /// <summary>The amplitude 0 … 1 of a slider (0 → 0, 100 → 1, even in dB between).</summary>
        public static float Amplitude(int slider) => slider <= 0 ? 0f : (float)Math.Pow(10.0, ToDecibels(slider) / 20.0);

        /// <summary>A slider's level in dB (0 → −80 = silent, 100 → 0, evenly spaced between).</summary>
        public static float ToDecibels(int slider)
        {
            if (slider <= 0)
            {
                return SilentDecibels;
            }

            return -RangeDecibels * (100 - Math.Min(100, slider)) / 100f;
        }

        private static int Clamp(int v) => Math.Max(0, Math.Min(100, v));
    }
}
