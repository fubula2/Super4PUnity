using UnityEngine;

public enum PlayOrientation { Landscape = 0, Portrait = 1, Auto = 2 }

//Phones: the menu stays landscape. While playing, the way the screen is turned is the player's choice (settings button), never automatic
public static class MobileOrientation
{
    public static bool IsPortrait => Screen.height > Screen.width;

    public static PlayOrientation Saved
    {
        get { return (PlayOrientation)Mathf.Clamp(GameDataManager.GM.PlyrConfigData.PlayerOrientation, 0, 2); }
    }

    public static PlayOrientation Next(PlayOrientation o) { return (PlayOrientation)(((int)o + 1) % 3); }

    public static string Label(PlayOrientation o)
    {
        return o == PlayOrientation.Landscape ? "Landscape" : o == PlayOrientation.Portrait ? "Portrait" : "Follow the phone";
    }

    public static void Player() { Apply(Saved); }

    public static void Apply(PlayOrientation o)
    {
        if(!MobileLayout.Active) { return; }
        Screen.autorotateToPortraitUpsideDown = false;
        switch(o)
        {
            case PlayOrientation.Portrait:
                Screen.autorotateToPortrait = true;
                Screen.autorotateToLandscapeLeft = false;
                Screen.autorotateToLandscapeRight = false;
                Screen.orientation = ScreenOrientation.Portrait;
                break;
            case PlayOrientation.Auto:
                Screen.autorotateToPortrait = true;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
                break;
            default:
                Screen.autorotateToPortrait = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                //Going straight to AutoRotation does not turn a phone that is locked upright, so landscape is asked for
                //outright first; Settle() frees the screen again once it has turned
                Screen.orientation = IsPortrait ? ScreenOrientation.LandscapeLeft : ScreenOrientation.AutoRotation;
                break;
        }
    }

    //The menu is always landscape
    public static void Menu() { Apply(PlayOrientation.Landscape); }

    //Called once the screen has turned to landscape: free the screen to follow the phone between the two landscape directions
    public static void Settle()
    {
        if(!MobileLayout.Active) { return; }
        if(Screen.orientation != ScreenOrientation.AutoRotation && !IsPortrait) { Screen.orientation = ScreenOrientation.AutoRotation; }
    }
}
