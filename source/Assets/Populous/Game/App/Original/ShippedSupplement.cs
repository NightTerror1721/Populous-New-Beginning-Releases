using System.Collections.Generic;
using Populous.Conversion.Audio;
using Populous.Conversion.Pack;
using Populous.Conversion.Texts;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The <see cref="GameSupplement"/> in the build (<c>Resources/Supplement</c>).</summary>
    public static class ShippedSupplement
    {
        /// <summary>Its folder among the resources.</summary>
        public const string Folder = "Supplement/";

        /// <summary>The shaman designs 5-8.</summary>
        public const string Shamans = Folder + "shamans-5-8";

        /// <summary>The voices, one WAV each, named as their clip.</summary>
        public const string Voices = Folder + "Voices";

        private static readonly string[] Languages = { "en", "es" };

        /// <summary>Reads it.</summary>
        public static GameSupplement Load()
        {
            var texts = new Dictionary<string, string>();
            foreach (string code in Languages)
            {
                texts[code] = Resources.Load<TextAsset>(Folder + "texts-" + code).text;
            }

            var voices = new Dictionary<string, byte[]>();
            foreach (TextAsset voice in Resources.LoadAll<TextAsset>(Voices))
            {
                voices[AudioConverter.ModernVoicesFolder + voice.name] = voice.bytes;
            }

            return new GameSupplement(Resources.Load<TextAsset>(Shamans).bytes, new OwnTexts(texts), voices);
        }
    }
}
