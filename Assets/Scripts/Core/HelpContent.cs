using System.Text;

public enum HelpPlatform { Windows, Mac, Linux, Android, Ios }

//The text of the two help screens, written for the device the player is using (keys on computers, touch on phones)
public static class HelpContent
{
    public static bool IsMobile(HelpPlatform p) { return p == HelpPlatform.Android || p == HelpPlatform.Ios; }

    private static int Percent(double chance) { return (int)System.Math.Round(chance * 100); }

    //Playing: the controls
    public static string PlayControls(HelpPlatform p)
    {
        var sb = new StringBuilder();
        if(IsMobile(p))
        {
            sb.AppendLine("<b>Touch controls</b>");
            sb.AppendLine("Double-tap the picture:  hide / show the controls");
            sb.AppendLine("Pinch out / in:  fill the screen / show it whole");
            sb.AppendLine("House button (top):  back to the mod manager");
            if(p == HelpPlatform.Android) { sb.AppendLine("Back button:  back to the mod manager"); }
            sb.AppendLine("Turn the phone upright:  the picture fills the screen and the lists hide (pull them out from the edges)");
            sb.AppendLine("Bottom bar:  change music, music and video volume");
        }
        else
        {
            sb.AppendLine("<b>Keyboard and mouse</b>");
            sb.AppendLine("[U]:  hide / show the controls");
            sb.AppendLine(p == HelpPlatform.Mac
                ? "[F] or double-click the picture:  full screen (or the green window button)"
                : "[F] / [F11] or double-click the picture:  full screen / window");
            sb.AppendLine("[<] / [>]:  change music");
            sb.AppendLine("[M]:  music on / off");
            sb.AppendLine("[N]:  video sound on / off");
            sb.AppendLine("[H]:  open / close this help");
            sb.AppendLine("[Esc] or the house button (top):  back to the mod manager");
            sb.AppendLine("Resolution box (top):  change the window size");
        }
        return sb.ToString().TrimEnd();
    }

    //Playing: what the pose list does
    public static string PlayPoses(HelpPlatform p)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<b>Poses</b>");
        sb.AppendLine(IsMobile(p) ? "Tap a pose:  play it next" : "Click a pose:  play it next");
        if(IsMobile(p)) { sb.AppendLine("Hold a pose:  switch it off, so it is skipped. Hold it again to bring it back."); }
        else
        {
            sb.AppendLine(p == HelpPlatform.Mac
                ? "Right-click a pose (two-finger click on a trackpad) or hold it:  switch it off, so it is skipped. Do it again to bring it back."
                : "Right-click a pose or hold it:  switch it off, so it is skipped. Do it again to bring it back.");
        }
        sb.AppendLine("Switched-off poses are dimmed with a red number. One pose per character always stays on.");
        return sb.ToString().TrimEnd();
    }

    //Playing: the two mode buttons (Char list and Pose list)
    public static string PlayModes()
    {
        var sb = new StringBuilder();
        sb.AppendLine("<b>Char and Pose mode buttons</b>");
        sb.AppendLine("Each list has its own button; press it to go to the next mode.");
        sb.AppendLine("Loop:  stay on the same one");
        sb.AppendLine("Order:  go through them in order (with Pose on Order, the character changes after its last pose)");
        sb.AppendLine("Light Random:  usually the next one, but a " + Percent(RandomMix.LightChance) + "% chance of a random one");
        sb.AppendLine("Half Random:  usually the next one, but a " + Percent(RandomMix.HalfChance) + "% chance of a random one");
        sb.AppendLine("Random:  a random one every time");
        sb.AppendLine("Changing the Pose mode never changes which character is lined up next.");
        return sb.ToString().TrimEnd();
    }

    //Mod manager: importing, exporting and the buttons
    public static string MenuTips(HelpPlatform p)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<b>Getting and using mods</b>");
        sb.AppendLine("Get Mods:  download characters and music from the library.");
        sb.AppendLine(IsMobile(p)
            ? "Mods Folder:  Import files (.zip / .rar / folders, or music), or open the folder in your Files app."
            : "Mods Folder:  Import files (.zip / .rar / folders, or music), open the folder, or choose another one.");
        if(p == HelpPlatform.Android) { sb.AppendLine("Open or share a .zip / .rar to this app from your Files app to import it straight away."); }
        sb.AppendLine("Refresh (the arrow):  read the folders again.");
        if(!IsMobile(p)) { sb.AppendLine("Export:  join the selected characters' clips into one video, with a mixer for the clip sound and the music (needs ffmpeg)."); }
        sb.AppendLine("Char Mode and Pose Mode:  the starting modes (Loop, Order, Light Random, Half Random, Random).");
        sb.AppendLine("The version at the top turns red when a newer one is out.");
        sb.AppendLine("Open the help menu while playing to see the controls for your device.");
        return sb.ToString().TrimEnd();
    }
}
