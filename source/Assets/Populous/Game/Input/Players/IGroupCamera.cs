namespace Populous.Input.Players
{
    /// <summary>
    /// Brings the camera to a command group of the local tribe (plan F6.6: Alt + key, and the double tap of D18). The
    /// scene implements it (the planet camera and the group's focus point, Q7); an interface, so the controller is tested
    /// with fakes.
    /// </summary>
    public interface IGroupCamera
    {
        /// <summary>Jumps to <paramref name="group"/>'s focus point; false (the camera stays) when the group is empty.</summary>
        bool FocusOnGroup(int group);
    }
}
