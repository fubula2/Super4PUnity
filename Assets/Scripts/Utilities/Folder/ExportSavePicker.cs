#if UNITY_STANDALONE || UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

//The "save as" dialog for the exported video: osascript on Mac, PowerShell on Windows, zenity or kdialog on Linux
public class ExportSavePicker : MonoBehaviour
{
    private volatile string pendingResult;
    private Action<string> pendingCallback;
    private bool isOpen;

    public static ExportSavePicker Create(GameObject host) { return host.GetComponent<ExportSavePicker>() ?? host.AddComponent<ExportSavePicker>(); }

    //onPicked runs on the main thread with the chosen path (".mp4" added when missing); it is not called on cancel.
    //Linux without zenity or kdialog saves straight into the default folder instead.
    public void Pick(string defaultName, string defaultFolder, Action<string> onPicked)
    {
        if(isOpen) { return; }
        isOpen = true;
        pendingCallback = onPicked;
        var folder = !string.IsNullOrEmpty(defaultFolder) && Directory.Exists(defaultFolder) ? defaultFolder : DefaultFolder();
        Task.Run(() =>
        {
            try { pendingResult = Run(defaultName, folder) ?? string.Empty; }
            catch(Exception e) { UnityEngine.Debug.LogWarning("Save dialog failed: " + e.Message); pendingResult = string.Empty; }
        });
    }

    //Videos, else Documents, else the home folder
    public static string DefaultFolder()
    {
        foreach(var folder in new[] { Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
        {
            if(!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) { return folder; }
        }
        return Directory.GetCurrentDirectory();
    }

    private void Update()
    {
        if(pendingResult == null) { return; }
        var result = pendingResult;
        pendingResult = null;
        isOpen = false;
        if(result.Length > 0) { pendingCallback?.Invoke(result); }
    }

    private static string Run(string defaultName, string folder)
    {
        var info = new ProcessStartInfo { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
        switch(ExportRunner.Os)
        {
            case DesktopOs.Windows:
                info.FileName = "powershell";
                info.ArgumentList.Add("-NoProfile"); info.ArgumentList.Add("-STA"); info.ArgumentList.Add("-Command");
                info.ArgumentList.Add("[Console]::OutputEncoding=[Text.Encoding]::UTF8; Add-Type -AssemblyName System.Windows.Forms; " +
                    "$d=New-Object System.Windows.Forms.SaveFileDialog; $d.Title='Save the video as'; $d.Filter='MP4 video (*.mp4)|*.mp4'; $d.DefaultExt='mp4'; $d.AddExtension=$true; $d.OverwritePrompt=$true; " +
                    "$d.FileName=$env:S4P_NAME; if($env:S4P_DIR){$d.InitialDirectory=$env:S4P_DIR}; if($d.ShowDialog() -eq 'OK'){[Console]::Out.Write($d.FileName)}");
                info.EnvironmentVariables["S4P_NAME"] = defaultName;
                info.EnvironmentVariables["S4P_DIR"] = folder;
                break;
            case DesktopOs.Mac:
                info.FileName = "/usr/bin/osascript";
                info.ArgumentList.Add("-e"); info.ArgumentList.Add("on run argv");
                info.ArgumentList.Add("-e"); info.ArgumentList.Add("return POSIX path of (choose file name with prompt \"Save the video as\" default name (item 1 of argv) default location (POSIX file (item 2 of argv)))");
                info.ArgumentList.Add("-e"); info.ArgumentList.Add("end run");
                info.ArgumentList.Add(defaultName); info.ArgumentList.Add(folder);
                break;
            default:
                var suggested = Path.Combine(folder, defaultName);
                var tool = LinuxTool();
                if(tool == null) { return ExportNames.Unique(suggested, File.Exists); }   //no dialog available: save into the default folder
                info.FileName = tool;
                if(tool == "zenity")
                {
                    info.ArgumentList.Add("--file-selection"); info.ArgumentList.Add("--save"); info.ArgumentList.Add("--confirm-overwrite");
                    info.ArgumentList.Add("--title=Save the video as"); info.ArgumentList.Add("--filename=" + suggested);
                }
                else { info.ArgumentList.Add("--getsavefilename"); info.ArgumentList.Add(suggested); info.ArgumentList.Add("*.mp4|MP4 video"); }
                break;
        }
        using(var process = Process.Start(info))
        {
            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            if(process.ExitCode != 0 || output.Length == 0) { return null; }
            return output.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ? output : output + ".mp4";
        }
    }

    private static string LinuxTool()
    {
        foreach(var name in new[] { "zenity", "kdialog" })
        {
            foreach(var dir in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(':'))
            {
                if(dir.Length > 0 && File.Exists(Path.Combine(dir, name))) { return name; }
            }
        }
        return null;
    }
}
#endif
