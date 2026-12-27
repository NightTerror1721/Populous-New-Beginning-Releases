using UnityEngine;

namespace Populous.Assets
{
    /// <summary>
    /// The original's pictures the interface and the effects draw, and the texts that go with them (plan F18.5.3). A key is the
    /// file's Resources path ("Ui/Cursor/walk-00"). The project's own files answer it in Krampus's build
    /// (<see cref="BuiltInSprites"/>), the player's pack in the shareable one; a mod's folder can (F19.3).
    /// </summary>
    public interface IGameSprites
    {
        /// <summary>The picture <paramref name="key"/>, or null. It belongs to the source: never destroy it.</summary>
        Texture2D Texture(string key);

        /// <summary>The text file <paramref name="key"/> (without extension), or null.</summary>
        string Text(string key);

        /// <summary>Says that <paramref name="texture"/> was copied and is not needed any more; asking for it again loads it again.</summary>
        void Release(Texture2D texture);
    }
}
