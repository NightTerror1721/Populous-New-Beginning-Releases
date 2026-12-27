using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Theme
{
    /// <summary>
    /// The HUD's sprites of one look, by our names (plan F13 D8): written by <c>Populous &gt; Import &gt; HUD sprites</c> from
    /// the original's <c>hfx0-0.dat</c>; packed in one atlas per theme (D20 (2)). Textures are readable so baked surfaces can
    /// be composed from them on the CPU. <see cref="Get"/> does not allocate after the first call.
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/UI/HUD sprite set", fileName = "HudSprites")]
    public sealed class HudSpriteSet : ScriptableObject
    {
        [SerializeField, Tooltip("Texels per virtual pixel of these sprites (1 = the original's, 2 = upscaled by the importer).")]
        private int _scale = 1;

        [SerializeField]
        private Sprite[] _sprites = System.Array.Empty<Sprite>();

        private Dictionary<string, Sprite> _byName;

        /// <summary>Texels per virtual pixel.</summary>
        public int Scale => Mathf.Max(1, _scale);

        /// <summary>Every sprite.</summary>
        public IReadOnlyList<Sprite> Sprites => _sprites;

        /// <summary>The sprite named <paramref name="name"/>, or null.</summary>
        public Sprite Get(string name)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, Sprite>(_sprites.Length, System.StringComparer.Ordinal);
                foreach (Sprite sprite in _sprites)
                {
                    if (sprite != null)
                    {
                        _byName[sprite.name] = sprite;
                    }
                }
            }

            return name != null && _byName.TryGetValue(name, out Sprite found) ? found : null;
        }

        /// <summary>Replaces the sprites (importer, tests).</summary>
        public void Set(Sprite[] sprites, int scale)
        {
            _sprites = sprites ?? System.Array.Empty<Sprite>();
            _scale = Mathf.Max(1, scale);
            _byName = null;
        }

        private void OnValidate() => _byName = null;
    }
}
