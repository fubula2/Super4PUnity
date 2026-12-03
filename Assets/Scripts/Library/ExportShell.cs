using System;
using System.Diagnostics;
using System.IO;

//Showing and opening the finished video on each desktop
public static class ExportShell
{
    //Shows the file (or folder) in the file manager
    public static void Reveal(string path)
    {
        try
        {
            switch(ExportRunner.Os)
            {
                case DesktopOs.Windows:
                    Process.Start(new ProcessStartInfo("explorer.exe", Directory.Exists(path) ? "\"" + path + "\"" : "/select,\"" + path + "\"") { UseShellExecute = true });
                    break;
                case DesktopOs.Mac:
                    Process.Start("/usr/bin/open", Directory.Exists(path) ? "\"" + path + "\"" : "-R \"" + path.Replace("\"", "\\\"") + "\"");
                    break;
                default:
                    //Linux file managers cannot all select a file, so the folder is opened
                    Process.Start("xdg-open", "\"" + (Directory.Exists(path) ? path : Path.GetDirectoryName(path)) + "\"");
                    break;
            }
        }
        catch(Exception e) { UnityEngine.Debug.LogWarning("Could not open the folder: " + e.Message); }
    }

    //Opens the file in the default video player
    public static void Open(string path)
    {
        try
        {
            switch(ExportRunner.Os)
            {
                case DesktopOs.Windows: Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); break;
                case DesktopOs.Mac: Process.Start("/usr/bin/open", "\"" + path.Replace("\"", "\\\"") + "\""); break;
                default: Process.Start("xdg-open", "\"" + path + "\""); break;
            }
        }
        catch(Exception e) { UnityEngine.Debug.LogWarning("Could not open the video: " + e.Message); }
    }
}
