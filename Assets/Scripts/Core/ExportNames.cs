using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

//File names for exported videos
public static class ExportNames
{
    private const int MaxName = 80;

    public static string Sanitize(string name)
    {
        if(string.IsNullOrWhiteSpace(name)) { return "video"; }
        var bad = new HashSet<char>("\\/:*?\"<>|".ToCharArray());
        var cleaned = new string(name.Select(c => bad.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        return cleaned.Length == 0 ? "video" : cleaned;
    }

    //"Ankha", "Ankha + Bulma", "Ankha + Bulma + 3 more"
    public static string DefaultName(IReadOnlyList<string> characters)
    {
        var names = characters.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
        if(names.Count == 0) { return "Super4PUnity video"; }
        var text = names.Count <= 2 ? string.Join(" + ", names) : names[0] + " + " + names[1] + " + " + (names.Count - 2) + " more";
        text = Sanitize(text);
        return text.Length > MaxName ? text.Substring(0, MaxName).TrimEnd() : text;
    }

    //Adds " (2)", " (3)"... until the name is free
    public static string Unique(string path, Func<string, bool> exists)
    {
        if(!exists(path)) { return path; }
        var folder = Path.GetDirectoryName(path);
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for(var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(folder ?? string.Empty, stem + " (" + i + ")" + ext);
            if(!exists(candidate)) { return candidate; }
        }
        return path;
    }

    //One file per character next to the chosen name: "<chosen>_<Character>.mp4"
    public static string SeparatePath(string chosenPath, string character)
    {
        var folder = Path.GetDirectoryName(chosenPath) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(chosenPath);
        return Path.Combine(folder, stem + "_" + Sanitize(character) + ".mp4");
    }

    //Rough size of the result, for the "about N MB" hint
    public static long EstimateBytes(double seconds, int width, int height, double fps, VideoCodecKind codec, bool gpu)
    {
        var videoKbps = ExportEncoders.BitrateKbps(width, height, fps, codec) * (gpu ? 1.0 : 0.7);
        return (long)((videoKbps + 192) * 1000.0 / 8.0 * seconds);
    }

    public static string FormatSize(long bytes)
    {
        if(bytes >= 1024L * 1024 * 1024) { return (bytes / (1024.0 * 1024 * 1024)).ToString("0.0") + " GB"; }
        if(bytes >= 1024L * 1024) { return Math.Max(1, (int)Math.Round(bytes / (1024.0 * 1024))) + " MB"; }
        return Math.Max(1, (int)Math.Round(bytes / 1024.0)) + " KB";
    }

    //"~2 min left"
    public static string FormatRemaining(double seconds)
    {
        if(double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) { return string.Empty; }
        if(seconds < 10) { return "a few seconds left"; }
        if(seconds < 90) { return "~" + (int)Math.Round(seconds / 5) * 5 + " s left"; }
        return "~" + (int)Math.Round(seconds / 60) + " min left";
    }
}
