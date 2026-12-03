//A window bigger than the screen gets squeezed by the system into an odd shape, which leaves blank space in the menu
public static class WindowFit
{
    //Room left for the title bar, the menu bar and the dock or task bar
    private const float UsableWidth = 0.98f;
    private const float UsableHeight = 0.88f;

    //The wanted size, or the biggest size of the same shape that fits in a window on this screen
    public static (int Width, int Height) Windowed(int width, int height, int screenWidth, int screenHeight)
    {
        if(width <= 0 || height <= 0 || screenWidth <= 0 || screenHeight <= 0) { return (width, height); }
        var maxWidth = screenWidth * UsableWidth;
        var maxHeight = screenHeight * UsableHeight;
        if(width <= maxWidth && height <= maxHeight) { return (width, height); }
        var scale = System.Math.Min(maxWidth / width, maxHeight / height);
        return ((int)(width * scale), (int)(height * scale));
    }
}
