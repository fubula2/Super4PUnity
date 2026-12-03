using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public enum VideoCodecKind { H264, Hevc, Av1 }
public enum AudioCodecKind { Aac, Mp3, Opus }

//Which ffmpeg encoders exist on this machine and what the export may offer
public static class ExportEncoders
{
    private static readonly Dictionary<VideoCodecKind, string[]> Gpu = new Dictionary<VideoCodecKind, string[]>
    {
        { VideoCodecKind.H264, new[] { "h264_videotoolbox", "h264_nvenc", "h264_amf", "h264_qsv" } },
        { VideoCodecKind.Hevc, new[] { "hevc_videotoolbox", "hevc_nvenc", "hevc_amf", "hevc_qsv" } },
        { VideoCodecKind.Av1, new[] { "av1_nvenc", "av1_amf", "av1_qsv" } }
    };

    private static readonly Dictionary<VideoCodecKind, string> Cpu = new Dictionary<VideoCodecKind, string>
    {
        { VideoCodecKind.H264, "libx264" }, { VideoCodecKind.Hevc, "libx265" }, { VideoCodecKind.Av1, "libsvtav1" }
    };

    //Names from the lines of "ffmpeg -encoders" (" V....D libx264   description")
    public static HashSet<string> ParseEncoderNames(string text)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if(string.IsNullOrEmpty(text)) { return names; }
        foreach(var line in text.Split('\n'))
        {
            var m = Regex.Match(line, @"^\s*[VAS][\.A-Z]{5}\s+(\S+)\s");
            if(m.Success) { names.Add(m.Groups[1].Value); }
        }
        return names;
    }

    //The encoder to use for a codec, or null when this machine has none of that kind
    public static string Pick(VideoCodecKind codec, bool gpu, ISet<string> available)
    {
        if(gpu) { return Gpu[codec].FirstOrDefault(available.Contains); }
        return available.Contains(Cpu[codec]) ? Cpu[codec] : null;
    }

    public static bool IsGpuEncoder(string encoder) { return Gpu.Values.Any(list => list.Contains(encoder)); }

    public static IReadOnlyList<VideoCodecKind> AvailableCodecs(bool gpu, ISet<string> available)
    {
        return Enum.GetValues(typeof(VideoCodecKind)).Cast<VideoCodecKind>().Where(c => Pick(c, gpu, available) != null).ToList();
    }

    public static bool HasGpu(ISet<string> available)
    {
        return Gpu.Values.Any(list => list.Any(available.Contains));
    }

    public static IReadOnlyList<AudioCodecKind> AvailableAudio(ISet<string> available)
    {
        var list = new List<AudioCodecKind>();
        if(available.Contains("aac")) { list.Add(AudioCodecKind.Aac); }
        if(available.Contains("libmp3lame")) { list.Add(AudioCodecKind.Mp3); }
        if(available.Contains("libopus")) { list.Add(AudioCodecKind.Opus); }
        return list;
    }

    public static string Label(VideoCodecKind c) { return c == VideoCodecKind.H264 ? "H.264" : c == VideoCodecKind.Hevc ? "H.265 (HEVC)" : "AV1"; }
    public static string Label(AudioCodecKind c) { return c == AudioCodecKind.Aac ? "AAC" : c == AudioCodecKind.Mp3 ? "MP3" : "Opus"; }

    //Video bitrate for the hardware encoders (they have no quality setting that works everywhere)
    public static int BitrateKbps(int width, int height, double fps, VideoCodecKind codec)
    {
        var bitsPerPixel = codec == VideoCodecKind.H264 ? 0.11 : codec == VideoCodecKind.Hevc ? 0.075 : 0.06;
        var kbps = (int)(width * (double)height * Math.Max(1, fps) * bitsPerPixel / 1000.0);
        return Math.Max(800, Math.Min(60000, kbps));
    }

    public static IReadOnlyList<string> VideoArgs(string encoder, VideoCodecKind codec, int width, int height, double fps)
    {
        var args = new List<string> { "-c:v", encoder };
        if(IsGpuEncoder(encoder))
        {
            args.AddRange(new[] { "-b:v", BitrateKbps(width, height, fps, codec) + "k" });
            if(encoder.EndsWith("_videotoolbox")) { args.AddRange(new[] { "-allow_sw", "1" }); }
        }
        else if(encoder == "libx264") { args.AddRange(new[] { "-preset", "veryfast", "-crf", "20" }); }
        else if(encoder == "libx265") { args.AddRange(new[] { "-preset", "veryfast", "-crf", "24" }); }
        else { args.AddRange(new[] { "-preset", "8", "-crf", "32" }); }
        if(codec == VideoCodecKind.Hevc) { args.AddRange(new[] { "-tag:v", "hvc1" }); }   //so Apple players accept it
        return args;
    }

    public static IReadOnlyList<string> AudioArgs(AudioCodecKind codec)
    {
        switch(codec)
        {
            case AudioCodecKind.Mp3: return new[] { "-c:a", "libmp3lame", "-b:a", "192k" };
            case AudioCodecKind.Opus: return new[] { "-c:a", "libopus", "-b:a", "160k" };
            default: return new[] { "-c:a", "aac", "-b:a", "192k" };
        }
    }
}

//Output sizes: never larger than the biggest clip, always even numbers
public static class ExportSizes
{
    private static readonly int[] Standard = { 2160, 1440, 1080, 720, 480, 360 };

    //The biggest clip decides the "original" size
    public static ClipInfo Largest(IReadOnlyList<ClipInfo> clips)
    {
        return clips.OrderByDescending(c => (long)c.Height * c.Width).First();
    }

    //Heights to offer: the original first, then the usual ones below it
    public static IReadOnlyList<int> HeightOptions(int originalHeight)
    {
        var list = new List<int> { originalHeight };
        list.AddRange(Standard.Where(h => h < originalHeight));
        return list;
    }

    public static (int Width, int Height) For(ClipInfo reference, int targetHeight)
    {
        var height = targetHeight <= 0 || targetHeight >= reference.Height ? reference.Height : targetHeight;
        var width = reference.Width * (double)height / reference.Height;
        return (Even(width), Even(height));
    }

    //The nearest even number (video sizes must be even)
    private static int Even(double v) { return Math.Max(2, (int)Math.Round(v / 2.0) * 2); }

    public static string Label(int width, int height) { return width + "x" + height; }
}
