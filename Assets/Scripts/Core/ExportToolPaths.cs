using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public enum DesktopOs { Windows, Mac, Linux }

//Where to look for ffmpeg and what to tell the player when it is missing
public static class ExportToolPaths
{
    public const string DownloadUrl = "https://ffmpeg.org/download.html";

    public static string FileName(string tool, DesktopOs os) { return os == DesktopOs.Windows ? tool + ".exe" : tool; }

    //The app's own folders first (so a copy placed next to the game wins), then PATH, then the usual install folders
    public static IReadOnlyList<string> SearchDirs(DesktopOs os, string pathEnv, IEnumerable<string> appDirs, IEnumerable<string> systemDirs)
    {
        var separator = os == DesktopOs.Windows ? ';' : ':';
        var list = new List<string>();
        if(appDirs != null) { list.AddRange(appDirs); }
        if(!string.IsNullOrEmpty(pathEnv)) { list.AddRange(pathEnv.Split(separator)); }
        if(systemDirs != null) { list.AddRange(systemDirs); }
        return list.Where(d => !string.IsNullOrWhiteSpace(d)).Select(d => d.Trim().Trim('"')).Distinct(StringComparer.Ordinal).ToList();
    }

    public static string Find(string tool, DesktopOs os, IEnumerable<string> dirs, Func<string, bool> exists)
    {
        var file = FileName(tool, os);
        foreach(var dir in dirs)
        {
            var candidate = Path.Combine(dir, file);
            if(exists(candidate)) { return candidate; }
        }
        return null;
    }

    public static string InstallHint(DesktopOs os)
    {
        switch(os)
        {
            case DesktopOs.Windows: return "ffmpeg was not found. Install it with the command  winget install ffmpeg  (then restart this app), or download it and put ffmpeg.exe and ffprobe.exe in a folder named ffmpeg next to the game.";
            case DesktopOs.Mac: return "ffmpeg was not found. Install it with:  brew install ffmpeg";
            default: return "ffmpeg was not found. Install it with your package manager, for example  sudo apt install ffmpeg  or  sudo pacman -S ffmpeg  (then restart this app).";
        }
    }
}
