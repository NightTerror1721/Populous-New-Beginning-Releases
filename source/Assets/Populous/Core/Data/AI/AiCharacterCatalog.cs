using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>The AI characters (plan F15.11a, <c>Content/AI/characters.json</c>); mods and campaigns add more by id.</summary>
    public sealed class AiCharacterCatalog
    {
        /// <summary>No characters.</summary>
        public static readonly AiCharacterCatalog Empty = new AiCharacterCatalog(Array.Empty<AiCharacter>());

        private readonly AiCharacter[] _characters;

        /// <summary>A catalog.</summary>
        public AiCharacterCatalog(IReadOnlyList<AiCharacter> characters)
        {
            if (characters == null)
            {
                throw new ArgumentNullException(nameof(characters));
            }

            _characters = new AiCharacter[characters.Count];
            for (int i = 0; i < characters.Count; i++)
            {
                _characters[i] = characters[i] ?? throw new ArgumentException("null character", nameof(characters));
            }
        }

        /// <summary>Number of characters.</summary>
        public int Count => _characters.Length;

        /// <summary>Character <paramref name="index"/>.</summary>
        public AiCharacter this[int index] => _characters[index];

        /// <summary>The character called <paramref name="id"/> (ordinal), or null.</summary>
        public AiCharacter Find(string id)
        {
            for (int i = 0; i < _characters.Length; i++)
            {
                if (string.Equals(_characters[i].Id, id, StringComparison.Ordinal))
                {
                    return _characters[i];
                }
            }

            return null;
        }

        /// <summary>How many characters the skirmish menu offers (<see cref="AiCharacterUse.Both"/> and <see cref="AiCharacterUse.Standard"/>).</summary>
        public int SkirmishCount => CountWhere(OfferedInSkirmish);

        /// <summary>The <paramref name="n"/>-th character the skirmish menu offers (0-based, catalog order), or null.</summary>
        public AiCharacter SkirmishAt(int n) => FindAt(n, OfferedInSkirmish);

        /// <summary>How many characters a tribe may draw at random (<see cref="AiCharacterUse.Both"/>).</summary>
        public int DrawableCount => CountWhere(Drawable);

        /// <summary>The <paramref name="n"/>-th character a tribe may draw at random (0-based, catalog order), or null.</summary>
        public AiCharacter DrawableAt(int n) => FindAt(n, Drawable);

        // Cached delegates: a method group would allocate one on every call.
        private static readonly Func<AiCharacter, bool> OfferedInSkirmish = c => c.Use == AiCharacterUse.Both || c.Use == AiCharacterUse.Standard;

        private static readonly Func<AiCharacter, bool> Drawable = c => c.Use == AiCharacterUse.Both;

        private int CountWhere(Func<AiCharacter, bool> where)
        {
            int count = 0;
            for (int i = 0; i < _characters.Length; i++)
            {
                if (where(_characters[i]))
                {
                    count++;
                }
            }

            return count;
        }

        private AiCharacter FindAt(int n, Func<AiCharacter, bool> where)
        {
            for (int i = 0; i < _characters.Length; i++)
            {
                if (where(_characters[i]) && n-- == 0)
                {
                    return _characters[i];
                }
            }

            return null;
        }
    }
}
