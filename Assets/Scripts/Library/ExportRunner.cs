using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public sealed class ExportJob
{
    public string Label;               //shown while it runs (a character's name, or empty for a single video)
    public List<ClipInfo> Clips = new List<ClipInfo>();
    public string OutputPath;
}

public sealed class ExportSettings
{
    public double ClipVolume = 1.0;
    public double MusicVolume = 1.0;
    public List<string> MusicPaths = new List<string>();
    public VideoCodecKind VideoCodec = VideoCodecKind.H264;
    public AudioCodecKind AudioCodec = AudioCodecKind.Aac;
    public bool Gpu = true;
    public int TargetHeight;           //0 = the biggest clip's size
}

//ffmpeg for the export: finding it, reading clips, and running the encodes. Everything here is meant for thread-pool threads;
//the UI polls the public fields.
public sealed class ExportRunner
{
    public volatile string Stage = "Starting";
    public volatile float Fraction;
    public volatile bool Done;
    public volatile string Error;     //null on success
    public volatile bool Cancelled;
    public readonly List<string> Outputs = new List<string>();
    public DateTime StartedUtc;

    private static readonly Dictionary<string, ClipInfo> ProbeCache = new Dictionary<string, ClipInfo>();
    private static HashSet<string> encoders;

    //Folders next to the app where a copy of ffmpeg may be placed; set on the main thread before use
    public static string[] AppDirs = new string[0];

    public static DesktopOs Os
    {
        get
        {
            if(Path.DirectorySeparatorChar == '\\') { return DesktopOs.Windows; }
            return Directory.Exists("/System/Library") ? DesktopOs.Mac : DesktopOs.Linux;
        }
    }

    private static IEnumerable<string> SystemDirs()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        switch(Os)
        {
            case DesktopOs.Windows:
                return new[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ffmpeg", "bin"),
                    "C:\\ffmpeg\\bin",
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "chocolatey", "bin"),
                    Path.Combine(home, "scoop", "shims")
                };
            case DesktopOs.Mac: return new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin" };
            default: return new[] { "/usr/bin", "/usr/local/bin", "/snap/bin", Path.Combine(home, ".local", "bin") };
        }
    }

    //Full path of a tool, or null (apps started from Finder or a launcher get a short PATH, so the usual install folders are searched too)
    public static string FindTool(string name)
    {
        var dirs = ExportToolPaths.SearchDirs(Os, Environment.GetEnvironmentVariable("PATH"), AppDirs, SystemDirs());
        return ExportToolPaths.Find(name, Os, dirs, File.Exists);
    }

    //Encoder names this ffmpeg has (read once). Hardware encoders are listed even when the machine has no such GPU,
    //so each one is tried on a tiny test picture and dropped if it fails.
    public static HashSet<string> Encoders(string ffmpeg)
    {
        lock(ProbeCache)
        {
            if(encoders != null) { return encoders; }
            try
            {
                var names = ExportEncoders.ParseEncoderNames(Run(ffmpeg, new[] { "-hide_banner", "-encoders" }, CancellationToken.None, 10000).Output);
                foreach(var gpuName in names.Where(ExportEncoders.IsGpuEncoder).ToList())
                {
                    if(!GpuEncoderWorks(ffmpeg, gpuName)) { names.Remove(gpuName); }
                }
                encoders = names;
            }
            catch(Exception) { encoders = new HashSet<string>(); }
            return encoders;
        }
    }

    private static bool GpuEncoderWorks(string ffmpeg, string encoder)
    {
        try
        {
            var result = Run(ffmpeg, new[] { "-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i", "color=c=black:s=640x360:r=30:d=0.2", "-pix_fmt", "yuv420p", "-c:v", encoder, "-f", "null", "-" }, CancellationToken.None, 15000);
            return result.ExitCode == 0;
        }
        catch(Exception) { return false; }
    }

    //Reads the clips (cached by path, size and time, so reopening the panel is instant); clips that cannot be read are left out
    public static List<ClipInfo> Probe(string ffprobe, IReadOnlyList<string> paths, Action<int, int> progress, CancellationToken ct)
    {
        var result = new List<ClipInfo>();
        for(var i = 0; i < paths.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Invoke(i + 1, paths.Count);
            var info = new FileInfo(paths[i]);
            if(!info.Exists) { continue; }
            var key = paths[i] + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            ClipInfo clip;
            lock(ProbeCache) { ProbeCache.TryGetValue(key, out clip); }
            if(clip == null)
            {
                clip = ProbeClip(ffprobe, paths[i], ct);
                if(clip == null) { continue; }
                lock(ProbeCache) { ProbeCache[key] = clip; }
            }
            result.Add(clip);
        }
        return result;
    }

    public async Task RunAsync(IReadOnlyList<ExportJob> jobs, ExportSettings settings, CancellationToken ct)
    {
        StartedUtc = DateTime.UtcNow;
        var temps = new List<string>();
        try
        {
            var ffmpeg = FindTool("ffmpeg");
            var ffprobe = FindTool("ffprobe");
            if(ffmpeg == null || ffprobe == null) { Error = "ffmpeg was not found. On a Mac, install it with:  brew install ffmpeg"; return; }
            var available = Encoders(ffmpeg);
            var encoder = ExportEncoders.Pick(settings.VideoCodec, settings.Gpu, available) ?? ExportEncoders.Pick(settings.VideoCodec, !settings.Gpu, available);
            if(encoder == null) { Error = "This ffmpeg cannot encode " + ExportEncoders.Label(settings.VideoCodec) + "."; return; }

            var tracks = new List<TrackInfo>();
            if(settings.MusicVolume > 0)
            {
                foreach(var path in settings.MusicPaths)
                {
                    var d = Run(ffprobe, new[] { "-v", "error", "-show_entries", "format=duration", "-of", "default=nw=1", path }, ct, 15000);
                    if(VideoExport.TryParseDuration(d.Output, out var seconds)) { tracks.Add(new TrackInfo { Path = path, Duration = seconds }); }
                }
            }

            for(var j = 0; j < jobs.Count; j++)
            {
                var job = jobs[j];
                var temp = job.OutputPath + ".part.mp4";
                temps.Add(temp);
                var total = VideoExport.TotalSeconds(job.Clips);
                var index = j;
                var label = jobs.Count > 1 ? "Encoding " + (j + 1) + " of " + jobs.Count + (string.IsNullOrEmpty(job.Label) ? string.Empty : ": " + job.Label) : "Encoding";

                IReadOnlyList<string> Args(string enc)
                {
                    return VideoExport.BuildArgs(new ExportOptions
                    {
                        Clips = job.Clips, Music = tracks, ClipVolume = settings.ClipVolume, MusicVolume = settings.MusicVolume, OutputPath = temp,
                        VideoEncoder = enc, VideoCodec = settings.VideoCodec, AudioCodec = settings.AudioCodec, TargetHeight = settings.TargetHeight
                    });
                }

                Stage = label;
                var error = await Task.Run(() => Encode(ffmpeg, Args(encoder), total, f => Fraction = (index + f) / jobs.Count, ct), ct).ConfigureAwait(false);

                //A graphics card that passed the quick test can still fail on a real clip: finish on the processor instead
                var cpu = ExportEncoders.Pick(settings.VideoCodec, false, available);
                if(error != null && ExportEncoders.IsGpuEncoder(encoder) && cpu != null)
                {
                    Stage = label + " (the graphics card failed, using the processor)";
                    error = await Task.Run(() => Encode(ffmpeg, Args(cpu), total, f => Fraction = (index + f) / jobs.Count, ct), ct).ConfigureAwait(false);
                }
                if(error != null) { Error = error; return; }

                if(File.Exists(job.OutputPath)) { File.Delete(job.OutputPath); }
                File.Move(temp, job.OutputPath);
                Outputs.Add(job.OutputPath);
            }
            Fraction = 1f;
        }
        catch(OperationCanceledException) { Cancelled = true; }
        catch(Exception e) { Error = "Export failed: " + e.Message; }
        finally
        {
            foreach(var temp in temps) { try { if(File.Exists(temp)) { File.Delete(temp); } } catch(IOException) { } catch(UnauthorizedAccessException) { } }
            Done = true;
        }
    }

    private static ClipInfo ProbeClip(string ffprobe, string path, CancellationToken ct)
    {
        var video = Run(ffprobe, new[] { "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height,r_frame_rate:format=duration", "-of", "default=nw=1", path }, ct, 15000);
        if(!VideoExport.TryParseVideoProbe(video.Output, out var clip)) { return null; }
        var audio = Run(ffprobe, new[] { "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=codec_type", "-of", "csv=p=0", path }, ct, 15000);
        clip.Path = path;
        clip.HasAudio = VideoExport.HasAudioStream(audio.Output);
        return clip;
    }

    //null on success, otherwise the reason
    private static string Encode(string ffmpeg, IReadOnlyList<string> args, double totalSeconds, Action<float> progress, CancellationToken ct)
    {
        var info = NewInfo(ffmpeg, args);
        var errors = new StringBuilder();
        using(var process = Process.Start(info))
        {
            process.ErrorDataReceived += (s, e) => { if(e.Data != null && errors.Length < 4000) { errors.AppendLine(e.Data); } };
            process.BeginErrorReadLine();
            using(ct.Register(() => { try { if(!process.HasExited) { process.Kill(); } } catch(Exception) { } }))
            {
                string line;
                while((line = process.StandardOutput.ReadLine()) != null)
                {
                    var seconds = VideoExport.ParseProgressLine(line);
                    if(seconds.HasValue && totalSeconds > 0) { progress((float)Math.Min(0.99, seconds.Value / totalSeconds)); }
                }
                process.WaitForExit();
            }
            ct.ThrowIfCancellationRequested();
            return process.ExitCode == 0 ? null : "ffmpeg stopped with an error:\n" + Tail(errors.ToString());
        }
    }

    private static string Tail(string text)
    {
        var lines = text.Split('\n');
        var start = Math.Max(0, lines.Length - 8);
        return string.Join("\n", lines, start, lines.Length - start).Trim();
    }

    private static ProcessStartInfo NewInfo(string file, IEnumerable<string> args)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach(var a in args) { info.ArgumentList.Add(a); }
        return info;
    }

    private static (string Output, int ExitCode) Run(string file, IEnumerable<string> args, CancellationToken ct, int timeoutMs)
    {
        using(var process = Process.Start(NewInfo(file, args)))
        {
            var stderr = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            using(ct.Register(() => { try { if(!process.HasExited) { process.Kill(); } } catch(Exception) { } }))
            {
                if(!process.WaitForExit(timeoutMs)) { try { process.Kill(); } catch(Exception) { } }
            }
            ct.ThrowIfCancellationRequested();
            return (output.Result, process.ExitCode);
        }
    }
}
