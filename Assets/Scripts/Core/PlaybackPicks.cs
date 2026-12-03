using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

//"Half Random" and "Light Random": usually the next one, sometimes a random one
public static class RandomMix
{
    public const double HalfChance = 0.5;
    public const double LightChance = 0.2;

    //roll is a number in [0,1); below the chance means "jump to a random one", otherwise the next one (wrapping at the end)
    public static int Pick(int current, int count, double chance, double roll, Func<int, int> randomIndex)
    {
        if(count <= 0) { return 0; }
        if(roll < chance) { return Math.Max(0, Math.Min(count - 1, randomIndex(count))); }
        return current + 1 >= count ? 0 : current + 1;
    }
}

//Moving between poses while skipping the ones the player turned off
public static class PoseCycle
{
    //The next enabled pose after current (no wrap), or -1 when there is none
    public static int NextAfter(int current, int count, Func<int, bool> enabled)
    {
        for(var i = Math.Max(-1, current) + 1; i < count; i++) { if(enabled(i)) { return i; } }
        return -1;
    }

    //The first enabled pose at or after start, wrapping around; start itself when every pose is off
    public static int NextEnabledCyclic(int start, int count, Func<int, bool> enabled)
    {
        if(count <= 0) { return 0; }
        for(var n = 0; n < count; n++)
        {
            var i = (Math.Max(0, start) + n) % count;
            if(enabled(i)) { return i; }
        }
        return Math.Max(0, Math.Min(count - 1, start));
    }

    //A random enabled pose (any pose when none is enabled)
    public static int RandomEnabled(int count, Func<int, bool> enabled, Func<int, int> randomIndex)
    {
        if(count <= 0) { return 0; }
        var on = Enumerable.Range(0, count).Where(enabled).ToList();
        if(on.Count == 0) { return randomIndex(count); }
        return on[randomIndex(on.Count)];
    }
}

//Which clips the player switched off, remembered by "<character folder>/<file name>"
public static class DisabledPoses
{
    public static string Key(string videoPath)
    {
        if(string.IsNullOrEmpty(videoPath)) { return string.Empty; }
        var parts = videoPath.Replace('\\', '/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length == 0) { return string.Empty; }
        return parts.Length == 1 ? parts[0] : parts[parts.Length - 2] + "/" + parts[parts.Length - 1];
    }

    public static bool IsDisabled(IEnumerable<string> list, string videoPath)
    {
        var key = Key(videoPath);
        return list != null && list.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
    }

    //Flips the clip; returns true when it is now switched off
    public static bool Toggle(List<string> list, string videoPath)
    {
        var key = Key(videoPath);
        var existing = list.FindIndex(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
        if(existing >= 0) { list.RemoveAt(existing); return false; }
        list.Add(key);
        return true;
    }

    //At least one pose of a character must stay on
    public static bool CanDisable(IReadOnlyList<string> characterClips, IEnumerable<string> disabled, string videoPath)
    {
        var others = characterClips.Where(c => !string.Equals(Key(c), Key(videoPath), StringComparison.OrdinalIgnoreCase));
        return others.Any(c => !IsDisabled(disabled, c));
    }
}
