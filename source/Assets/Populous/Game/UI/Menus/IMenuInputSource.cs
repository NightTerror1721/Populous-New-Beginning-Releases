namespace Populous.UI.Menus
{
    /// <summary>Where <see cref="ScreenHost"/> reads its input from (implemented by the Input layer's control map).</summary>
    public interface IMenuInputSource
    {
        /// <summary>This frame's input.</summary>
        MenuInput Read();
    }
}
