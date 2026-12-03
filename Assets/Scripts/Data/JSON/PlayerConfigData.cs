using System;

[Serializable]
public class PlayerConfigData
{
    public AspectResolution AspectResolution = AspectResolution.SevenTwenty;
    public bool IsFullscreen = false;

    //30 or 60; 0 means not chosen yet (see FrameRatePolicy)
    public int TargetFps;
    
    public float MusicVolume = 1f;
    public float VideoVolume = 1f;
    public float VoiceVolume = 1f;

    public PlaybackStyle CharPlaybackStyle = PlaybackStyle.Loop;
    public PlaybackStyle PosePlaybackStyle = PlaybackStyle.Loop;

    //A clicked pose plays straight away instead of waiting for the current one to end
    public bool SwitchOnClick;

    //Performance mode: 30 frames a second and the lighter video syncing phones use (no speed nudges, fewer seeks)
    public bool PerformanceMode;

    //The "Choose characters" pop-up shows icons instead of names
    public bool PickListIcons;

    //The title menu's character list shows icons instead of names
    public bool CharListIcons;
    public int CharIconSize;   //0 default, 1 larger, 2 largest

    //Empty means use the default mods location
    public string ModsPath;

    //Set once the player confirms the 18+ notice in Get Mods
    public bool AgeNoticeAccepted;

    //Get Mods sort order: 0 sheet, 1 newest first, 2 oldest first
    public int LibrarySort;

    //Update check: when it last ran (UTC, round-trip text) and a version the player chose not to be told about again
    public string LastUpdateCheckUtc;
    public string SkippedUpdateVersion;

    //The newest version the last update check found; the version label turns red while it is newer than this app
    public string NewestKnownVersion;

    //Poses the player switched off ("<character folder>/<file>"); they are skipped when playing
    public System.Collections.Generic.List<string> DisabledPoseKeys = new System.Collections.Generic.List<string>();

    //Export video (Mac test): the last choices, so the next export starts the same way
    public bool ExportSaved;
    public float ExportClipVolume = 1f;
    public float ExportMusicVolume = 1f;
    public int ExportVideoCodec;     //VideoCodecKind
    public int ExportAudioCodec;     //AudioCodecKind
    public bool ExportGpu = true;
    public int ExportHeight;         //0 = the biggest clip's size
    public string ExportFolder;      //where the last video was saved

    //Phones: the player's "don't remind me again" on the pinch-to-zoom hint
    public bool PinchHintDismissed;

    //Phones: how the player is turned while playing (0 landscape, 1 portrait, 2 follow the phone); chosen in the player's settings
    public int PlayerOrientation;
    //Phones held upright: how far the sound bar is raised (0 normal, 1 higher, 2 highest)
    public int SoundBarRaise;

    //Phones held upright: fill the screen (cropped) by default; pinch in to see the whole picture
    public bool VideoFillPortrait = false;

    //Phones: the video fills the screen (pinch out) instead of keeping its shape with bars (pinch in)
    public bool VideoFillScreen;

    //Android: the default music track packaged in the app has been copied into the music folder
    public bool DefaultMusicCopied;

    public string Version;

    //"Reset to defaults": the choices about looks, sound and playing. The mods folder, switched-off poses,
    //export choices and notices already answered are the player's own data and stay.
    public void ResetPreferences()
    {
        var d = new PlayerConfigData();
        AspectResolution = d.AspectResolution; IsFullscreen = d.IsFullscreen; TargetFps = d.TargetFps;
        MusicVolume = d.MusicVolume; VideoVolume = d.VideoVolume; VoiceVolume = d.VoiceVolume;
        CharPlaybackStyle = d.CharPlaybackStyle; PosePlaybackStyle = d.PosePlaybackStyle;
        SwitchOnClick = d.SwitchOnClick; PerformanceMode = d.PerformanceMode;
        PickListIcons = d.PickListIcons; CharListIcons = d.CharListIcons; CharIconSize = d.CharIconSize;
        PlayerOrientation = d.PlayerOrientation; SoundBarRaise = d.SoundBarRaise;
        VideoFillPortrait = d.VideoFillPortrait; VideoFillScreen = d.VideoFillScreen;
    }
}