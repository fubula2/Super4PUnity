using System.Linq;
using NUnit.Framework;

public class ExportToolPathsTests
{
    [Test]
    public void File_names_per_platform()
    {
        Assert.AreEqual("ffmpeg.exe", ExportToolPaths.FileName("ffmpeg", DesktopOs.Windows));
        Assert.AreEqual("ffmpeg", ExportToolPaths.FileName("ffmpeg", DesktopOs.Mac));
        Assert.AreEqual("ffprobe", ExportToolPaths.FileName("ffprobe", DesktopOs.Linux));
    }

    [Test]
    public void Search_order_is_app_folders_then_path_then_system_folders_without_duplicates()
    {
        var dirs = ExportToolPaths.SearchDirs(DesktopOs.Linux, "/usr/bin:/opt/x::/usr/bin", new[] { "/app/ffmpeg" }, new[] { "/usr/local/bin", "/opt/x" });
        CollectionAssert.AreEqual(new[] { "/app/ffmpeg", "/usr/bin", "/opt/x", "/usr/local/bin" }, dirs);
    }

    [Test]
    public void Windows_path_uses_semicolons_and_quotes_are_stripped()
    {
        var dirs = ExportToolPaths.SearchDirs(DesktopOs.Windows, "C:\\a;\"C:\\Program Files\\b\";", null, null);
        CollectionAssert.AreEqual(new[] { "C:\\a", "C:\\Program Files\\b" }, dirs);
    }

    [Test]
    public void Find_returns_the_first_existing_candidate()
    {
        var found = ExportToolPaths.Find("ffmpeg", DesktopOs.Linux, new[] { "/a", "/b", "/c" }, p => p == "/b/ffmpeg" || p == "/c/ffmpeg");
        Assert.AreEqual("/b/ffmpeg".Replace('/', System.IO.Path.DirectorySeparatorChar), found);
        Assert.IsNull(ExportToolPaths.Find("ffmpeg", DesktopOs.Linux, new[] { "/a" }, p => false));
    }

    [Test]
    public void Each_platform_has_its_own_hint()
    {
        StringAssert.Contains("winget", ExportToolPaths.InstallHint(DesktopOs.Windows));
        StringAssert.Contains("brew", ExportToolPaths.InstallHint(DesktopOs.Mac));
        StringAssert.Contains("apt", ExportToolPaths.InstallHint(DesktopOs.Linux));
    }
}
