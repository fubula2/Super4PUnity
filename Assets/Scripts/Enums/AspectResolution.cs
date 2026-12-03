public enum AspectResolution
{
    FiveSeventy = 0,    //no longer offered (see ResolutionChoices)
    SevenTwenty = 1,
    SevenSixty = 2,     //no longer offered
    NineHundred = 3,
    TenEighty = 4,
    ElevenForty = 5,    //2560 x 1440 (the old name is kept so saved settings still read)
    FourK = 6
}

//The window sizes the drop-downs offer. The saved value stays the enum, so a drop-down's index has to be translated.
public static class ResolutionChoices
{
    private static readonly AspectResolution[] Shown =
        { AspectResolution.SevenTwenty, AspectResolution.NineHundred, AspectResolution.TenEighty, AspectResolution.ElevenForty, AspectResolution.FourK };

    private static readonly string[] Names = { "1280 x 720", "1600 x 900", "1920 x 1080", "2560 x 1440", "3840 x 2160" };

    public static System.Collections.Generic.List<string> Labels => new System.Collections.Generic.List<string>(Names);

    //A saved size that is no longer offered counts as the smallest one
    public static int IndexOf(AspectResolution saved) { return System.Math.Max(0, System.Array.IndexOf(Shown, saved)); }

    public static AspectResolution At(int index) { return Shown[System.Math.Max(0, System.Math.Min(index, Shown.Length - 1))]; }
}
