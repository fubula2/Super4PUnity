using UnityEngine;

//Names, button order and random chances for the playback styles
public static class PlaybackStyleInfo
{
    //The order the in-game mode buttons step through: more and more random
    private static readonly PlaybackStyle[] Cycle =
    {
        PlaybackStyle.Loop, PlaybackStyle.Order, PlaybackStyle.LightRandom, PlaybackStyle.HalfRandom, PlaybackStyle.Random
    };

    public static PlaybackStyle Next(PlaybackStyle style)
    {
        var index = System.Array.IndexOf(Cycle, style);
        return Cycle[(index + 1) % Cycle.Length];
    }

    public static string Label(PlaybackStyle style)
    {
        switch(style)
        {
            case PlaybackStyle.HalfRandom: return "Half Random";
            case PlaybackStyle.LightRandom: return "Light Random";
            default: return style.ToString();
        }
    }

    //Menu drop-down entries, in enum order (so the drop-down index is the saved value)
    public static readonly string[] MenuLabels = { "Loop", "Order", "Random", "Half Random", "Light Random" };

    public static bool IsMix(PlaybackStyle style) { return style == PlaybackStyle.HalfRandom || style == PlaybackStyle.LightRandom; }

    //Chance of a random jump for the mixed styles
    public static double RandomChance(PlaybackStyle style)
    {
        return style == PlaybackStyle.HalfRandom ? RandomMix.HalfChance : style == PlaybackStyle.LightRandom ? RandomMix.LightChance : 0.0;
    }

    //The picture for the mode button: the Random picture stands in for the mixed styles (they have no picture of their own)
    public static string SpriteName(PlaybackStyle style)
    {
        return (IsMix(style) ? PlaybackStyle.Random : style) + "Button";
    }

    //Mixed styles tint the Random picture so they can be told apart at a glance
    public static Color Tint(PlaybackStyle style)
    {
        return style == PlaybackStyle.HalfRandom ? new Color(1f, 0.82f, 0.55f) : style == PlaybackStyle.LightRandom ? new Color(0.75f, 0.9f, 1f) : Color.white;
    }
}
