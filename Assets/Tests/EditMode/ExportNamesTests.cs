using System.Collections.Generic;
using NUnit.Framework;

public class ExportNamesTests
{
    [Test]
    public void Default_names()
    {
        Assert.AreEqual("Ankha", ExportNames.DefaultName(new[] { "Ankha" }));
        Assert.AreEqual("Ankha + Bulma", ExportNames.DefaultName(new[] { "Ankha", "Bulma" }));
        Assert.AreEqual("Ankha + Bulma + 2 more", ExportNames.DefaultName(new[] { "Ankha", "Bulma", "C", "D" }));
        Assert.AreEqual("Super4PUnity video", ExportNames.DefaultName(new string[0]));
    }

    [Test]
    public void Bad_characters_are_replaced()
    {
        Assert.AreEqual("a_b_c", ExportNames.Sanitize("a/b:c"));
        Assert.AreEqual("video", ExportNames.Sanitize("  "));
        Assert.AreEqual("name", ExportNames.Sanitize("name."));
    }

    [Test]
    public void Unique_adds_a_number_until_free()
    {
        var taken = new HashSet<string> { "/o/a.mp4", "/o/a (2).mp4" };
        Assert.AreEqual("/o/a (3).mp4", ExportNames.Unique("/o/a.mp4", taken.Contains));
        Assert.AreEqual("/o/b.mp4", ExportNames.Unique("/o/b.mp4", taken.Contains));
    }

    [Test]
    public void Separate_paths_sit_next_to_the_chosen_name()
    {
        Assert.AreEqual("/o/My video_Ankha.mp4", ExportNames.SeparatePath("/o/My video.mp4", "Ankha"));
        Assert.AreEqual("/o/x_a_b.mp4", ExportNames.SeparatePath("/o/x.mp4", "a/b"));
    }

    [Test]
    public void Sizes_and_remaining_time_read_well()
    {
        Assert.AreEqual("5 MB", ExportNames.FormatSize(5 * 1024 * 1024));
        Assert.AreEqual("1.5 GB", ExportNames.FormatSize((long)(1.5 * 1024 * 1024 * 1024)));
        Assert.AreEqual("a few seconds left", ExportNames.FormatRemaining(4));
        Assert.AreEqual("~3 min left", ExportNames.FormatRemaining(180));
        Assert.AreEqual(string.Empty, ExportNames.FormatRemaining(double.NaN));
        Assert.Greater(ExportNames.EstimateBytes(60, 1280, 720, 60, VideoCodecKind.H264, true), ExportNames.EstimateBytes(60, 1280, 720, 60, VideoCodecKind.H264, false));
    }
}
