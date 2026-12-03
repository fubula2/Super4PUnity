using UnityEngine;

//Which device the help text should describe
public static class HelpPlatformInfo
{
    public static HelpPlatform Current
    {
        get
        {
            switch(Application.platform)
            {
                case RuntimePlatform.Android: return HelpPlatform.Android;
                case RuntimePlatform.IPhonePlayer: return HelpPlatform.Ios;
                case RuntimePlatform.OSXPlayer:
                case RuntimePlatform.OSXEditor: return HelpPlatform.Mac;
                case RuntimePlatform.LinuxPlayer:
                case RuntimePlatform.LinuxEditor: return HelpPlatform.Linux;
                default: return HelpPlatform.Windows;
            }
        }
    }
}
