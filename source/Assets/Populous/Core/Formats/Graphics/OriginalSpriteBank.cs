using System;

namespace Populous.Formats.Graphics
{
    /// <summary>A sprite bank (<c>HSPR0-0.DAT</c>, <c>HSPR1-0.DAT</c>…), decoded once. Indices from 0.</summary>
    public sealed class OriginalSpriteBank
    {
        private readonly OriginalSprite[] _sprites;

        internal OriginalSpriteBank(string sourceName, OriginalSprite[] sprites)
        {
            SourceName = sourceName;
            _sprites = sprites;
        }

        /// <summary>The file the bank came from, for messages.</summary>
        public string SourceName { get; }

        /// <summary>Sprites in the bank.</summary>
        public int Count => _sprites.Length;

        /// <summary>True when the index names a sprite of this bank.</summary>
        public bool Contains(int index) => (uint)index < (uint)_sprites.Length;

        /// <summary>The sprite at an index.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Not in the bank.</exception>
        public OriginalSprite this[int index]
        {
            get
            {
                if (!Contains(index))
                {
                    throw new ArgumentOutOfRangeException(nameof(index), index, SourceName + " has " + _sprites.Length + " sprites");
                }

                return _sprites[index];
            }
        }
    }
}
