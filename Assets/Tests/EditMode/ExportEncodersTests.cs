using System.Linq;
using NUnit.Framework;

public class ExportEncodersTests
{
    private const string Sample =
        "Encoders:\n V..... = Video\n ------\n" +
        " V....D libx264              libx264 H.264 / AVC\n" +
        " V....D libx265              libx265 H.265 / HEVC\n" +
        " V....D h264_videotoolbox    VideoToolbox H.264 Encoder (codec h264)\n" +
        " V....D hevc_videotoolbox    VideoToolbox H.265 Encoder (codec hevc)\n" +
        " A....D aac                  AAC (Advanced Audio Coding)\n" +
        " A....D libmp3lame           libmp3lame MP3\n";

    [Test]
    public void Encoder_names_are_read_from_the_listing()
    {
        var names = ExportEncoders.ParseEncoderNames(Sample);
        Assert.IsTrue(names.Contains("libx264"));
        Assert.IsTrue(names.Contains("hevc_videotoolbox"));
        Assert.IsTrue(names.Contains("aac"));
        Assert.IsFalse(names.Contains("Video"));
        Assert.IsFalse(names.Contains("libsvtav1"));
    }

    [Test]
    public void Pick_prefers_the_requested_kind_and_returns_null_when_missing()
    {
        var names = ExportEncoders.ParseEncoderNames(Sample);
        Assert.AreEqual("h264_videotoolbox", ExportEncoders.Pick(VideoCodecKind.H264, true, names));
        Assert.AreEqual("libx265", ExportEncoders.Pick(VideoCodecKind.Hevc, false, names));
        Assert.IsNull(ExportEncoders.Pick(VideoCodecKind.Av1, false, names));
        Assert.IsNull(ExportEncoders.Pick(VideoCodecKind.Av1, true, names));
    }

    [Test]
    public void Available_lists()
    {
        var names = ExportEncoders.ParseEncoderNames(Sample);
        CollectionAssert.AreEqual(new[] { VideoCodecKind.H264, VideoCodecKind.Hevc }, ExportEncoders.AvailableCodecs(true, names));
        CollectionAssert.AreEqual(new[] { AudioCodecKind.Aac, AudioCodecKind.Mp3 }, ExportEncoders.AvailableAudio(names));
        Assert.IsTrue(ExportEncoders.HasGpu(names));
    }

    [Test]
    public void Bitrate_grows_with_size_and_is_clamped()
    {
        var small = ExportEncoders.BitrateKbps(640, 360, 30, VideoCodecKind.H264);
        var big = ExportEncoders.BitrateKbps(1920, 1080, 60, VideoCodecKind.H264);
        Assert.Greater(big, small);
        Assert.GreaterOrEqual(ExportEncoders.BitrateKbps(16, 16, 1, VideoCodecKind.H264), 800);
        Assert.LessOrEqual(ExportEncoders.BitrateKbps(7680, 4320, 120, VideoCodecKind.H264), 60000);
        Assert.Less(ExportEncoders.BitrateKbps(1280, 720, 60, VideoCodecKind.Av1), ExportEncoders.BitrateKbps(1280, 720, 60, VideoCodecKind.H264));
    }

    [Test]
    public void Height_options_start_with_the_original_and_never_go_above_it()
    {
        CollectionAssert.AreEqual(new[] { 720, 480, 360 }, ExportSizes.HeightOptions(720));
        CollectionAssert.AreEqual(new[] { 1080, 720, 480, 360 }, ExportSizes.HeightOptions(1080));
        CollectionAssert.AreEqual(new[] { 540, 480, 360 }, ExportSizes.HeightOptions(540));
    }

    [Test]
    public void Size_keeps_the_aspect_and_is_even()
    {
        var clip = new ClipInfo { Width = 1280, Height = 720 };
        Assert.AreEqual((640, 360), ExportSizes.For(clip, 360));
        Assert.AreEqual((1280, 720), ExportSizes.For(clip, 0));
        Assert.AreEqual((854, 480), ExportSizes.For(clip, 480));
    }

    [Test]
    public void Largest_clip_decides()
    {
        var clips = new[] { new ClipInfo { Width = 640, Height = 360 }, new ClipInfo { Width = 1920, Height = 1080 } };
        Assert.AreEqual(1080, ExportSizes.Largest(clips).Height);
    }
}
