using System;
using System.Collections.Generic;
using Populous.Conversion.Texts;

namespace Populous.Conversion.Pack
{
    /// <summary>
    /// What the game itself brings to an import (plan F18.5.6), for a copy that lacks it: only our own work and what
    /// the community made for the 1.5 (shaman designs 5-8, sixteen spell voices). What the copy has always comes first.
    /// </summary>
    public sealed class GameSupplement
    {
        /// <summary>Nothing: only what the copy has.</summary>
        public static readonly GameSupplement None = new GameSupplement(null, OwnTexts.None, new Dictionary<string, byte[]>());

        /// <summary>A supplement; <paramref name="modernShamans"/> may be null.</summary>
        public GameSupplement(byte[] modernShamans, OwnTexts texts, IReadOnlyDictionary<string, byte[]> voices)
        {
            ModernShamans = modernShamans;
            Texts = texts ?? throw new ArgumentNullException(nameof(texts));
            Voices = voices ?? throw new ArgumentNullException(nameof(voices));
        }

        /// <summary>The patch of <see cref="People.ModernShamans"/>, or null.</summary>
        public byte[] ModernShamans { get; }

        /// <summary>Our translations of the original's texts.</summary>
        public OwnTexts Texts { get; }

        /// <summary>Clip key → WAV file: the voices of the spells the original recorded none for.</summary>
        public IReadOnlyDictionary<string, byte[]> Voices { get; }
    }
}
