using System.Linq;
using NUnit.Framework;

public class VideoExportTests
{
    private static ClipInfo Clip(string path, double dur = 10, bool audio = true, int w = 1280, int h = 720, double fps = 60)
    {
        return new ClipInfo { Path = path, Duration = dur, HasAudio = audio, Width = w, Height = h, Fps = fps };
    }

    [Test]
    public void Video_probe_is_read()
    {
        Assert.IsTrue(VideoExport.TryParseVideoProbe("width=1280\nheight=720\nr_frame_rate=60/1\nduration=12.500000\n", out var c));
        Assert.AreEqual(1280, c.Width);
        Assert.AreEqual(720, c.Height);
        Assert.AreEqual(60, c.Fps, 0.001);
        Assert.AreEqual(12.5, c.Duration, 0.001);
    }

    [Test]
    public void Video_probe_without_size_or_duration_fails()
    {
        Assert.IsFalse(VideoExport.TryParseVideoProbe("width=1280\nheight=720\n", out _));
        Assert.IsFalse(VideoExport.TryParseVideoProbe("", out _));
        Assert.IsFalse(VideoExport.TryParseVideoProbe("width=0\nheight=0\nduration=3\n", out _));
    }

    [Test]
    public void Rates_parse()
    {
        Assert.AreEqual(29.97, VideoExport.ParseRate("30000/1001"), 0.01);
        Assert.AreEqual(25, VideoExport.ParseRate("25"), 0.001);
        Assert.AreEqual(0, VideoExport.ParseRate("0/0"));
        Assert.AreEqual(0, VideoExport.ParseRate(null));
    }

    [Test]
    public void Progress_line_gives_seconds()
    {
        Assert.AreEqual(2.5, VideoExport.ParseProgressLine("out_time_us=2500000").Value, 0.0001);
        Assert.IsNull(VideoExport.ParseProgressLine("frame=10"));
        Assert.IsNull(VideoExport.ParseProgressLine("out_time_us=N/A"));
    }

    [Test]
    public void Length_text()
    {
        Assert.AreEqual("45 s", VideoExport.FormatLength(45));
        Assert.AreEqual("2:03", VideoExport.FormatLength(123));
        Assert.AreEqual("1:02:03", VideoExport.FormatLength(3723));
    }

    [Test]
    public void Music_plan_repeats_tracks_to_cover_the_video()
    {
        var plan = VideoExport.MusicPlan(new[] { new TrackInfo { Path = "a.ogg", Duration = 30 }, new TrackInfo { Path = "b.ogg", Duration = 20 } }, 100);
        CollectionAssert.AreEqual(new[] { "a.ogg", "b.ogg", "a.ogg", "b.ogg" }, plan.Select(t => t.Path));   //30+20+30+20 = 100
        Assert.AreEqual(0, VideoExport.MusicPlan(new TrackInfo[0], 100).Count);
        Assert.AreEqual(1, VideoExport.MusicPlan(new[] { new TrackInfo { Path = "a.ogg", Duration = 300 } }, 100).Count);
    }

    [Test]
    public void Args_keep_paths_as_single_items_and_end_with_the_output()
    {
        var o = new ExportOptions { Clips = new[] { Clip("/m/a b \"x\".mp4") }, OutputPath = "/out/my video.mp4" };
        var args = VideoExport.BuildArgs(o);
        CollectionAssert.Contains(args, "/m/a b \"x\".mp4");
        Assert.AreEqual("/out/my video.mp4", args.Last());
    }

    [Test]
    public void Without_music_only_clip_audio_is_used()
    {
        var o = new ExportOptions { Clips = new[] { Clip("a.mp4"), Clip("b.mp4") }, OutputPath = "o.mp4", ClipVolume = 0.5 };
        var graph = Graph(VideoExport.BuildArgs(o));
        StringAssert.Contains("concat=n=2:v=1:a=1[vc][ac]", graph);
        StringAssert.Contains("volume=0.5", graph);
        StringAssert.DoesNotContain("amix", graph);
    }

    [Test]
    public void Music_is_mixed_with_its_own_volume_and_trimmed_to_the_video()
    {
        var o = new ExportOptions
        {
            Clips = new[] { Clip("a.mp4", 40) }, OutputPath = "o.mp4", ClipVolume = 1.0, MusicVolume = 0.25,
            Music = new[] { new TrackInfo { Path = "m.ogg", Duration = 25 } }
        };
        var args = VideoExport.BuildArgs(o);
        var graph = Graph(args);
        StringAssert.Contains("amix=inputs=2:duration=first", graph);
        StringAssert.Contains("volume=0.25,atrim=0:40", graph);
        StringAssert.Contains("afade=t=out:st=38", graph);
        Assert.AreEqual(2, args.Count(a => a == "m.ogg"));   //25 s of music repeated to cover 40 s
    }

    [Test]
    public void Music_at_zero_volume_is_left_out()
    {
        var o = new ExportOptions { Clips = new[] { Clip("a.mp4") }, OutputPath = "o.mp4", MusicVolume = 0, Music = new[] { new TrackInfo { Path = "m.ogg", Duration = 25 } } };
        var args = VideoExport.BuildArgs(o);
        CollectionAssert.DoesNotContain(args, "m.ogg");
    }

    [Test]
    public void Clip_without_sound_gets_silence_of_its_length()
    {
        var o = new ExportOptions { Clips = new[] { Clip("a.mp4", 7.5, audio: false), Clip("b.mp4") }, OutputPath = "o.mp4" };
        var args = VideoExport.BuildArgs(o).ToList();
        var lavfi = args.IndexOf("lavfi");
        Assert.Greater(lavfi, 0);
        Assert.AreEqual("-t", args[lavfi + 1]);
        Assert.AreEqual("7.5", args[lavfi + 2]);
        StringAssert.Contains("[2:a:0]", Graph(args));   //the silence is input 2, after the two clips
    }

    [Test]
    public void Output_uses_the_biggest_clips_size_made_even_and_the_fastest_frame_rate()
    {
        var o = new ExportOptions { Clips = new[] { Clip("a.mp4", 5, true, 640, 360, 30), Clip("b.mp4", 5, true, 1281, 721, 60) }, OutputPath = "o.mp4" };
        var graph = Graph(VideoExport.BuildArgs(o));
        StringAssert.Contains("fps=60,scale=1280:720", graph);
    }

    [Test]
    public void Target_height_scales_down_but_never_up()
    {
        var clips = new[] { Clip("a.mp4", 5, true, 1280, 720, 30) };
        StringAssert.Contains("scale=640:360", Graph(VideoExport.BuildArgs(new ExportOptions { Clips = clips, OutputPath = "o.mp4", TargetHeight = 360 })));
        StringAssert.Contains("scale=1280:720", Graph(VideoExport.BuildArgs(new ExportOptions { Clips = clips, OutputPath = "o.mp4", TargetHeight = 1080 })));
    }

    [Test]
    public void Encoder_and_audio_choices_reach_the_arguments()
    {
        var clips = new[] { Clip("a.mp4") };
        var hevc = VideoExport.BuildArgs(new ExportOptions { Clips = clips, OutputPath = "o.mp4", VideoEncoder = "hevc_videotoolbox", VideoCodec = VideoCodecKind.Hevc, AudioCodec = AudioCodecKind.Opus });
        CollectionAssert.Contains(hevc, "hevc_videotoolbox");
        CollectionAssert.Contains(hevc, "hvc1");
        CollectionAssert.Contains(hevc, "libopus");
        var x264 = VideoExport.BuildArgs(new ExportOptions { Clips = clips, OutputPath = "o.mp4" });
        CollectionAssert.Contains(x264, "libx264");
        CollectionAssert.Contains(x264, "aac");
        CollectionAssert.Contains(x264, "-crf");
    }

    [Test]
    public void No_clips_is_an_error()
    {
        Assert.Throws<System.ArgumentException>(() => VideoExport.BuildArgs(new ExportOptions { OutputPath = "o.mp4" }));
    }

    private static string Graph(System.Collections.Generic.IReadOnlyList<string> args)
    {
        return args[args.ToList().IndexOf("-filter_complex") + 1];
    }
}
