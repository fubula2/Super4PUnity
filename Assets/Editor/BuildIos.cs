using System;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;

// iPhone / iPad build. Unity makes an Xcode project, and Xcode (not Unity) turns it into an app. The result is an UNSIGNED .ipa: it is
// meant for sideloading with AltStore (or similar), which signs it with the installer's own Apple ID.
//   Unity -batchmode -nographics -projectPath . -executeMethod BuildIos.Build
// Needs the iOS Build Support module, and Xcode (with the iOS SDK) for the last step.
public static class BuildIos
{
    private const string XcodeDir = "Builds/iOS/xcode";

    public static void Build()
    {
        var version = PlayerSettings.bundleVersion;
        var ipa = "Builds/iOS/Super4PUnity_v" + version + "_ios.ipa";
        Directory.CreateDirectory("Builds/iOS");

        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "Super4PUnity.app");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        PlayerSettings.iOS.buildNumber = VersionCode(version).ToString();
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        SetIcon();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = XcodeDir,
            target = BuildTarget.iOS,
            options = BuildOptions.None
        });
        if(report.summary.result != BuildResult.Succeeded) { Debug.Log("iOS build failed: " + report.summary.result); EditorApplication.Exit(1); return; }
        Debug.Log("Xcode project: " + XcodeDir);

        if(!Run("/usr/bin/xcrun", "--sdk", "iphoneos", "--show-sdk-path"))
        {
            Debug.Log("Xcode (with the iOS SDK) is not installed, so only the Xcode project was made: " + XcodeDir + ". Install Xcode and run this build again to get the .ipa.");
            EditorApplication.Exit(0);
            return;
        }
        EditorApplication.Exit(MakeIpa(ipa) ? 0 : 1);
    }

    //Archive without signing, then wrap the app as Payload/<app> inside a zip named .ipa
    private static bool MakeIpa(string ipa)
    {
        var archive = "Builds/iOS/Super4PUnity.xcarchive";
        var payload = "Builds/iOS/Payload";
        if(Directory.Exists(archive)) { Directory.Delete(archive, true); }
        if(Directory.Exists(payload)) { Directory.Delete(payload, true); }
        if(File.Exists(ipa)) { File.Delete(ipa); }

        var ok = Run("/usr/bin/xcodebuild", "-project", XcodeDir + "/Unity-iPhone.xcodeproj", "-scheme", "Unity-iPhone", "-configuration", "Release",
            "-sdk", "iphoneos", "-archivePath", archive, "archive", "CODE_SIGNING_ALLOWED=NO", "CODE_SIGNING_REQUIRED=NO", "CODE_SIGN_IDENTITY=");
        if(!ok) { return false; }

        var app = Directory.GetDirectories(archive + "/Products/Applications", "*.app").FirstOrDefault();
        if(app == null) { Debug.Log("The archive holds no app."); return false; }

        Directory.CreateDirectory(payload);
        ok = Run("/usr/bin/ditto", "--norsrc", "--noextattr", "--noqtn", app, payload + "/" + Path.GetFileName(app));
        if(ok)
        {
            BuildScrub.ReplaceHomePath(payload);   //releases are public: the builder's home folder must not be inside
            ok = RunIn("Builds/iOS", "/usr/bin/zip", "-r", "-X", Path.GetFileName(ipa), "Payload");
        }
        if(Directory.Exists(payload)) { Directory.Delete(payload, true); }
        Debug.Log(ok ? "iOS package: " + ipa : "Packaging failed");
        return ok;
    }

    //Every size of the app icon is filled from the project's own tile
    private static void SetIcon()
    {
        var tile = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprites/Single/ExeIcon.png");
        if(tile == null) { return; }
        try
        {
            var count = PlayerSettings.GetIconSizes(NamedBuildTarget.iOS, IconKind.Application).Length;
            PlayerSettings.SetIcons(NamedBuildTarget.iOS, Enumerable.Repeat(tile, count).ToArray(), IconKind.Application);
        }
        catch(Exception e) { Debug.LogWarning("iOS icon was not set: " + e.Message); }
    }

    //2.1.0 -> 20100: always rises with the version number
    private static int VersionCode(string version)
    {
        var parts = version.Split('.');
        int Part(int i) { return i < parts.Length && int.TryParse(parts[i], out var n) ? n : 0; }
        return Part(0) * 10000 + Part(1) * 100 + Part(2);
    }

    //Lets the player put mods in the app's folder through the Files app (iPhone: Files > On My iPhone > Super4PUnity)
    [PostProcessBuild(100)]
    public static void AddFileSharing(BuildTarget target, string pathToBuiltProject)
    {
        if(target != BuildTarget.iOS) { return; }
        var plist = Path.Combine(pathToBuiltProject, "Info.plist");
        if(!File.Exists(plist)) { return; }
        var text = File.ReadAllText(plist);
        if(text.Contains("UIFileSharingEnabled")) { return; }
        var end = text.LastIndexOf("</dict>", StringComparison.Ordinal);
        if(end < 0) { return; }
        File.WriteAllText(plist, text.Insert(end, "\t<key>UIFileSharingEnabled</key>\n\t<true/>\n\t<key>LSSupportsOpeningDocumentsInPlace</key>\n\t<true/>\n"));
    }

    private static bool Run(string file, params string[] arguments) { return RunIn(null, file, arguments); }

    private static bool RunIn(string workingDirectory, string file, params string[] arguments)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
        if(workingDirectory != null) { info.WorkingDirectory = workingDirectory; }
        foreach(var a in arguments) { info.ArgumentList.Add(a); }
        try
        {
            using(var p = Process.Start(info))
            {
                var output = p.StandardOutput.ReadToEnd();
                var error = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if(p.ExitCode != 0) { Debug.Log(file + " failed (" + p.ExitCode + "): " + (error.Length > 0 ? error : output)); }
                return p.ExitCode == 0;
            }
        }
        catch(Exception e) { Debug.Log(file + " could not run: " + e.Message); return false; }
    }
}
