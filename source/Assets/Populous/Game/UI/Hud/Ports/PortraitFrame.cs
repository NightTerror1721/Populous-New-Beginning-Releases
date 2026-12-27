using UnityEngine;

namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// A portrait frame: the sheet sprite, the sheet's shade mask (null = nothing recoloured) and the raw tribe 1-8 whose colours
    /// it is drawn in (0 = the art's own), as the world draws the person (plan F19.4.4).
    /// </summary>
    public readonly struct PortraitFrame
    {
        public PortraitFrame(Sprite sprite, Texture mask, int tribe)
        {
            Sprite = sprite;
            Mask = mask;
            Tribe = tribe;
        }

        public Sprite Sprite { get; }

        public Texture Mask { get; }

        public int Tribe { get; }
    }
}
