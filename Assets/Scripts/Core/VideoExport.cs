using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

public sealed class ClipInfo
{
    public string Path;
    public int Width;
    public int Height;
    public double Fps;
    public double Duration;
    public bool HasAudio;
}

public sealed class TrackInfo
{
    public string Path;
    public double Duration;
}

public sealed class ExportOptions
{
    public IReadOnlyList<ClipInfo> Clips = new List<ClipInfo>();
    public IReadOnlyList<TrackInfo> Music = new List<TrackInfo>();   //played one after the other, repeated to fill the video
    public double ClipVolume = 1.0;    //1.0 = unchanged, 0 = silent
    public double MusicVolume = 1.0;
    public string OutputPath;
    public string VideoEncoder = "libx264";            //an ffmpeg encoder name (see ExportEncoders.Pick)
    public VideoCodecKind VideoCodec = VideoCodecKind.H264;
    public AudioCodecKind AudioCodec = AudioCodecKind.Aac;
    public int TargetHeight;                           //0 = the biggest clip's size; never larger than that
}

//Joins clips (and optionally music) into one mp4 with ffmpeg: what to run and how to read its output
public static class VideoExport
{
    private const int SampleRate = 48000;
    private const double FadeSeconds = 2.0;
    private const int MaxMusicInputs = 300;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    //ffprobe output of "-show_entries stream=width,height,r_frame_rate:format=duration -of default=nw=1" for the first video stream
    public static bool TryParseVideoProbe(string text, out ClipInfo clip)
    {
        clip = new ClipInfo();
        var values = ReadPairs(text);
        if(!values.TryGetValue("width", out var w) || !int.TryParse(w, out clip.Width) || clip.Width <= 0) { return false; }
        if(!values.TryGetValue("height", out var h) || !int.TryParse(h, out clip.Height) || clip.Height <= 0) { return false; }
        if(!values.TryGetValue("duration", out var d) || !double.TryParse(d, NumberStyles.Float, Inv, out clip.Duration) || clip.Duration <= 0) { return false; }
        clip.Fps = values.TryGetValue("r_frame_rate", out var r) ? ParseRate(r) : 0;
        if(clip.Fps < 1 || clip.Fps > 240) { clip.Fps = 30; }
        return true;
    }

    public static bool TryParseDuration(string text, out double seconds)
    {
        seconds = 0;
        return ReadPairs(text).TryGetValue("duration", out var d) && double.TryParse(d, NumberStyles.Float, Inv, out seconds) && seconds > 0;
    }

    //Anything printed for an audio stream means the clip has sound
    public static bool HasAudioStream(string probeText) { return !string.IsNullOrWhiteSpace(probeText); }

    //"60/1", "30000/1001" or "25"
    public static double ParseRate(string rate)
    {
        if(string.IsNullOrWhiteSpace(rate)) { return 0; }
        var parts = rate.Split('/');
        if(!double.TryParse(parts[0], NumberStyles.Float, Inv, out var n)) { return 0; }
        if(parts.Length == 1) { return n; }
        return double.TryParse(parts[1], NumberStyles.Float, Inv, out var d) && d > 0 ? n / d : 0;
    }

    public static double TotalSeconds(IReadOnlyList<ClipInfo> clips) { return clips.Sum(c => c.Duration); }

    //"1:02:03" or "2:03" or "45 s"
    public static string FormatLength(double seconds)
    {
        var total = (int)Math.Round(seconds);
        var h = total / 3600;
        var m = total % 3600 / 60;
        var s = total % 60;
        return h > 0 ? h + ":" + m.ToString("00") + ":" + s.ToString("00") : m > 0 ? m + ":" + s.ToString("00") : s + " s";
    }

    //Seconds of output written so far, from the "out_time_us=" lines of "-progress pipe:1"; null for other lines
    public static double? ParseProgressLine(string line)
    {
        if(string.IsNullOrEmpty(line) || !line.StartsWith("out_time_us=", StringComparison.Ordinal)) { return null; }
        return long.TryParse(line.Substring("out_time_us=".Length), out var us) && us >= 0 ? us / 1000000.0 : (double?)null;
    }

    //The tracks repeated until they cover the video (a list that is empty or has no length gives none)
    public static IReadOnlyList<TrackInfo> MusicPlan(IReadOnlyList<TrackInfo> tracks, double videoSeconds)
    {
        var plan = new List<TrackInfo>();
        var usable = tracks.Where(t => t.Duration > 0.5).ToList();
        if(usable.Count == 0 || videoSeconds <= 0) { return plan; }
        double covered = 0;
        while(covered < videoSeconds && plan.Count < MaxMusicInputs)
        {
            foreach(var t in usable)
            {
                plan.Add(t);
                covered += t.Duration;
                if(covered >= videoSeconds || plan.Count >= MaxMusicInputs) { break; }
            }
        }
        return plan;
    }

    public static IReadOnlyList<string> BuildArgs(ExportOptions o)
    {
        if(o.Clips.Count == 0) { throw new ArgumentException("No clips to export."); }
        var size = ExportSizes.For(ExportSizes.Largest(o.Clips), o.TargetHeight);
        var width = size.Width;
        var height = size.Height;
        var fps = Math.Round(Math.Min(120, o.Clips.Max(c => c.Fps)), 3);   //the fastest clip decides, so 60 fps clips are not thinned out
        var total = TotalSeconds(o.Clips);
        var music = o.MusicVolume > 0 ? MusicPlan(o.Music, total) : new List<TrackInfo>();

        var args = new List<string> { "-hide_banner", "-nostdin", "-y", "-loglevel", "error" };
        foreach(var c in o.Clips) { args.Add("-i"); args.Add(c.Path); }

        //Clips without sound get a stretch of silence of the same length so the pieces can be joined
        var silence = new Dictionary<int, int>();
        var next = o.Clips.Count;
        for(var i = 0; i < o.Clips.Count; i++)
        {
            if(o.Clips[i].HasAudio) { continue; }
            args.Add("-f"); args.Add("lavfi");
            args.Add("-t"); args.Add(o.Clips[i].Duration.ToString("0.###", Inv));
            args.Add("-i"); args.Add("anullsrc=r=" + SampleRate + ":cl=stereo");
            silence[i] = next++;
        }
        var musicStart = next;
        foreach(var t in music) { args.Add("-i"); args.Add(t.Path); }

        var f = new StringBuilder();
        for(var i = 0; i < o.Clips.Count; i++)
        {
            f.Append("[" + i + ":v]fps=" + fps.ToString("0.###", Inv) + ",scale=" + width + ":" + height + ":force_original_aspect_ratio=decrease,pad=" + width + ":" + height +
                ":(ow-iw)/2:(oh-ih)/2:color=black,setsar=1,format=yuv420p[v" + i + "];");
            var src = silence.TryGetValue(i, out var k) ? k : i;
            f.Append("[" + src + ":a:0]aresample=" + SampleRate + ",aformat=sample_fmts=fltp:channel_layouts=stereo,asetpts=N/SR/TB[a" + i + "];");
        }
        for(var i = 0; i < o.Clips.Count; i++) { f.Append("[v" + i + "][a" + i + "]"); }
        f.Append("concat=n=" + o.Clips.Count + ":v=1:a=1[vc][ac];");
        f.Append("[ac]volume=" + Volume(o.ClipVolume) + "[cl];");

        if(music.Count > 0)
        {
            for(var j = 0; j < music.Count; j++)
            {
                f.Append("[" + (musicStart + j) + ":a:0]aresample=" + SampleRate + ",aformat=sample_fmts=fltp:channel_layouts=stereo,asetpts=N/SR/TB[m" + j + "];");
            }
            for(var j = 0; j < music.Count; j++) { f.Append("[m" + j + "]"); }
            f.Append("concat=n=" + music.Count + ":v=0:a=1[mc];");
            f.Append("[mc]volume=" + Volume(o.MusicVolume) + ",atrim=0:" + total.ToString("0.###", Inv));
            if(total > FadeSeconds * 2) { f.Append(",afade=t=out:st=" + (total - FadeSeconds).ToString("0.###", Inv) + ":d=" + FadeSeconds.ToString("0.###", Inv)); }
            f.Append("[mf];");
            f.Append("[cl][mf]amix=inputs=2:duration=first:dropout_transition=0:normalize=0,alimiter=limit=0.97[aout]");
        }
        else { f.Append("[cl]alimiter=limit=0.97[aout]"); }

        args.Add("-filter_complex"); args.Add(f.ToString());
        args.Add("-map"); args.Add("[vc]");
        args.Add("-map"); args.Add("[aout]");
        args.AddRange(ExportEncoders.VideoArgs(o.VideoEncoder, o.VideoCodec, width, height, fps));
        args.AddRange(ExportEncoders.AudioArgs(o.AudioCodec));
        args.Add("-movflags"); args.Add("+faststart");
        args.Add("-progress"); args.Add("pipe:1"); args.Add("-nostats");
        args.Add(o.OutputPath);
        return args;
    }

    private static string Volume(double v) { return Math.Max(0, Math.Min(4, v)).ToString("0.###", Inv); }

    private static Dictionary<string, string> ReadPairs(string text)
    {
        var result = new Dictionary<string, string>();
        if(string.IsNullOrEmpty(text)) { return result; }
        foreach(var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            var eq = line.IndexOf('=');
            if(eq <= 0) { continue; }
            var key = line.Substring(0, eq);
            if(!result.ContainsKey(key)) { result[key] = line.Substring(eq + 1); }
        }
        return result;
    }
}
