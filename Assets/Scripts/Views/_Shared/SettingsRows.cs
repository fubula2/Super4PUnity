using System;
using System.Collections.Generic;

//The rows of the settings window. The title menu and the player share the ones that apply to both.
public static class SettingsRows
{
    private static PlayerConfigData Cfg => GameDataManager.GM.PlyrConfigData;

    //Performance mode, and end-pose or on-click transitions
    public static List<PlaySettingsPanel.Row> Shared(Action onChanged)
    {
        return new List<PlaySettingsPanel.Row>
        {
            Toggle("Performance mode", () => Cfg.PerformanceMode, v => { Cfg.PerformanceMode = v; MobilePerformance.ApplyFrameRate(); }, "On", "Off", onChanged),
            Toggle("Transitions", () => Cfg.SwitchOnClick, v => Cfg.SwitchOnClick = v, "On-click", "End-pose", onChanged)
        };
    }

    //The title menu: the mods folder actions, the shared rows, and how its character list looks
    public static List<PlaySettingsPanel.Row> Menu(List<PlaySettingsPanel.Row> folderRows, Action onChanged)
    {
        var rows = new List<PlaySettingsPanel.Row>(folderRows);
        rows.AddRange(Shared(onChanged));
        rows.Add(Toggle("Character list", () => Cfg.CharListIcons, v => Cfg.CharListIcons = v, "Icons", "Names", onChanged));
        rows.Add(new PlaySettingsPanel.Row
        {
            //Also changed by Ctrl/Cmd + scroll or a pinch over the character list
            Label = () => "Icon size: " + ModListItem.SizeNames[ModListItem.SizeIndex] + (Cfg.CharListIcons ? string.Empty : " (icons only)"),
            Click = () =>
            {
                Cfg.CharIconSize = (ModListItem.SizeIndex + 1) % ModListItem.SizeNames.Length;
                GameDataManager.GM.SavePlyrCfgData();
                onChanged?.Invoke();
            }
        });
        return rows;
    }

    private const float ConfirmSeconds = 5f;

    //Needs a second press, so one stray tap does not undo the player's choices
    public static PlaySettingsPanel.Row ResetToDefaults(Action apply)
    {
        var armedUntil = 0f;
        return new PlaySettingsPanel.Row
        {
            Label = () => UnityEngine.Time.unscaledTime < armedUntil ? "Press again to reset" : "Reset to defaults",
            Click = () =>
            {
                if(UnityEngine.Time.unscaledTime >= armedUntil) { armedUntil = UnityEngine.Time.unscaledTime + ConfirmSeconds; return; }
                armedUntil = 0f;
                Cfg.ResetPreferences();
                GameDataManager.GM.SavePlyrCfgData();
                apply?.Invoke();
            }
        };
    }

    public static PlaySettingsPanel.Row Toggle(string name, Func<bool> get, Action<bool> set, string onText, string offText, Action onChanged)
    {
        return new PlaySettingsPanel.Row
        {
            Label = () => name + ": " + (get() ? onText : offText),
            Click = () => { set(!get()); GameDataManager.GM.SavePlyrCfgData(); onChanged?.Invoke(); }
        };
    }
}
