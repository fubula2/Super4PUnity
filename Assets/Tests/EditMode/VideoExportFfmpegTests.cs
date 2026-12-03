using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;

//Runs the real ffmpeg on small generated clips (skipped when ffmpeg is not installed)
public class VideoExportFfmpegTests
{
    private string work;
    private string ffmpeg;
    private string ffprobe;

    [SetUp]
    public void SetUp()
    {
        work = ArchiveTestHelper.NewTempDir("exp");
        ffmpeg = Find("ffmpeg");
        ffprobe = Find("ffprobe");
        if(ffmpeg == null || ffprobe == null) { Assert.Ignore("ffmpeg is not installed"); }
    }

    [TearDown]
    public void TearDown() { ArchiveTestHelper.Delete(work); }

    private static string Find(string name)
    {
        foreach(var dir in new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin" })
        {
            var p = Path.Combine(dir, name);
            if(File.Exists(p)) { return p; }
        }
        return null;
    }

    private static string Run(string file, params string[] args)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach(var a in args) { info.ArgumentList.Add(a); }
        using(var p = Process.Start(info))
        {
            var err = p.StandardError.ReadToEndAsync();
            var o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if(p.ExitCode != 0) { throw new System.Exception(file + " failed: " + err.Result); }
            return o;
        }
    }

    private string MakeClip(string name, int w, int h, int fps, double seconds, bool audio)
    {
        var path = Path.Combine(work, name);
        var args = new List<string> { "-y", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc=size=" + w + "x" + h + ":rate=" + fps + ":duration=" + seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        if(audio) { args.AddRange(new[] { "-f", "lavfi", "-i", "sine=frequency=440:duration=" + seconds.ToString(System.Globalization.CultureInfo.InvariantCulture), "-c:a", "aac" }); }
        args.AddRange(new[] { "-c:v", "libx264", "-pix_fmt", "yuv420p", path });
        Run(ffmpeg, args.ToArray());
        return path;
    }

    private ClipInfo Probe(string path)
    {
        Assert.IsTrue(VideoExport.TryParseVideoProbe(Run(ffprobe, "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height,r_frame_rate:format=duration", "-of", "default=nw=1", path), out var clip));
        clip.Path = path;
        clip.HasAudio = VideoExport.HasAudioStream(Run(ffprobe, "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=codec_type", "-of", "csv=p=0", path));
        return clip;
    }

    [Test]
    public void Joins_mixed_clips_with_music_into_one_video_of_the_total_length()
    {
        var a = Probe(MakeClip("a.mp4", 640, 360, 30, 2, true));
        var b = Probe(MakeClip("b.mp4", 320, 240, 25, 1.5, false));   //different size and rate, and no sound
        Assert.IsTrue(a.HasAudio);
        Assert.IsFalse(b.HasAudio);

        var music = Path.Combine(work, "m.wav");
        Run(ffmpeg, "-y", "-loglevel", "error", "-f", "lavfi", "-i", "sine=frequency=220:duration=1", music);
        Assert.IsTrue(VideoExport.TryParseDuration(Run(ffprobe, "-v", "error", "-show_entries", "format=duration", "-of", "default=nw=1", music), out var musicLength));

        var output = Path.Combine(work, "out.mp4");
        var options = new ExportOptions
        {
            Clips = new[] { a, b }, Music = new[] { new TrackInfo { Path = music, Duration = musicLength } },
            ClipVolume = 1.0, MusicVolume = 0.5, OutputPath = output
        };
        Run(ffmpeg, VideoExport.BuildArgs(options).ToArray());

        Assert.IsTrue(File.Exists(output));
        Assert.IsTrue(VideoExport.TryParseVideoProbe(Run(ffprobe, "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height,r_frame_rate:format=duration", "-of", "default=nw=1", output), out var result));
        Assert.AreEqual(640, result.Width);
        Assert.AreEqual(360, result.Height);
        Assert.AreEqual(3.5, result.Duration, 0.3);
        Assert.IsTrue(VideoExport.HasAudioStream(Run(ffprobe, "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=codec_type", "-of", "csv=p=0", output)));
    }

    [Test]
    public void Full_hd_clips_set_the_size_and_smaller_ones_are_scaled_up()
    {
        var small = Probe(MakeClip("a.mp4", 1280, 720, 60, 0.5, true));
        var big = Probe(MakeClip("b.mp4", 1920, 1080, 60, 0.5, true));
        var output = Path.Combine(work, "out.mp4");
        Run(ffmpeg, VideoExport.BuildArgs(new ExportOptions { Clips = new[] { small, big }, OutputPath = output }).ToArray());

        var result = Probe(output);
        Assert.AreEqual(1920, result.Width);
        Assert.AreEqual(1080, result.Height);
        Assert.AreEqual(60, result.Fps, 0.5);
        Assert.AreEqual(1.0, result.Duration, 0.2);
    }

    [Test]
    public void Silent_mix_still_produces_a_valid_file()
    {
        var a = Probe(MakeClip("a.mp4", 320, 240, 30, 1, true));
        var output = Path.Combine(work, "out.mp4");
        Run(ffmpeg, VideoExport.BuildArgs(new ExportOptions { Clips = new[] { a }, ClipVolume = 0, OutputPath = output }).ToArray());
        Assert.IsTrue(File.Exists(output));
    }

    [Test]
    public void Chosen_codec_audio_and_size_are_used()
    {
        var names = ExportEncoders.ParseEncoderNames(Run(ffmpeg, "-hide_banner", "-encoders"));
        var encoder = ExportEncoders.Pick(VideoCodecKind.Hevc, false, names);
        if(encoder == null || !names.Contains("libmp3lame")) { Assert.Ignore("this ffmpeg has no x265 or mp3"); }

        var a = Probe(MakeClip("a.mp4", 640, 360, 30, 1, true));
        var output = Path.Combine(work, "out.mp4");
        Run(ffmpeg, VideoExport.BuildArgs(new ExportOptions
        {
            Clips = new[] { a }, OutputPath = output, VideoEncoder = encoder, VideoCodec = VideoCodecKind.Hevc, AudioCodec = AudioCodecKind.Mp3, TargetHeight = 180
        }).ToArray());

        var video = Run(ffprobe, "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=codec_name,height", "-of", "default=nw=1", output);
        StringAssert.Contains("codec_name=hevc", video);
        StringAssert.Contains("height=180", video);
        StringAssert.Contains("codec_name=mp3", Run(ffprobe, "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=codec_name", "-of", "default=nw=1", output));
    }
}
