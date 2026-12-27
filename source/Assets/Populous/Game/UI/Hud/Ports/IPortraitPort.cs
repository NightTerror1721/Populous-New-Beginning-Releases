using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// The sprite a person shows in the world right now (its look, pose, frame and direction as the camera sees it), for the
    /// side panel's shaman portrait. The composition root implements it over the people's sheets; the HUD never reads them.
    /// </summary>
    public interface IPortraitPort
    {
        /// <summary>The frame of <paramref name="unit"/> now; its sprite is null when it is gone, dying or not drawable.</summary>
        PortraitFrame Portrait(EntityId unit);
    }
}
