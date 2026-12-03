using NUnit.Framework;

public class WindowFitTests
{
    [Test]
    public void ASizeThatFitsIsKept()
    {
        Assert.AreEqual((1280, 720), WindowFit.Windowed(1280, 720, 2560, 1440));
    }

    [Test]
    public void ATooBigSizeShrinksAndKeepsItsShape()
    {
        var (width, height) = WindowFit.Windowed(3840, 2160, 1920, 1080);
        Assert.LessOrEqual(width, 1920);
        Assert.LessOrEqual(height, 1080 * 0.88f);
        Assert.AreEqual(16f / 9f, (float)width / height, 0.01f);
    }

    [Test]
    public void AnUnknownScreenSizeChangesNothing()
    {
        Assert.AreEqual((3840, 2160), WindowFit.Windowed(3840, 2160, 0, 0));
    }
}
