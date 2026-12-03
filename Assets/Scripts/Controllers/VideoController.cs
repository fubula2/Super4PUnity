using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UnityEngine.InputSystem.InputAction;

public class VideoController : InputController
{
    public Canvas VideoControlsUI;

    public MusicPanel MusicPanel;
    public CharacterPanel CharacterPanel;
    public PosePanel PosePanel;
    public HelpPanel HelpPanel;
    public VideoDeck VideoDeck;
    public ResolutionPicker ResolutionPicker;

    public bool IsLoaded;

    public int ActiveCharIndex;
    public int ActivePoseIndex;
    public int SelectedCharIndex;
    public int NextCharIndex;
    public int NextPoseIndex;

    private int CharCount;
    public int ActivePoseCount;
    public int NextPoseCount;
    private int SelectedPoseCount;

    public static VideoController VC;

    protected virtual void Awake()
    {
        //Singleton pattern
        if (VC == null) {
            VC = this;
        }
        else if (VC != this) {
            Destroy(VC);
            VC = this;
        }     
    }

    override protected void Start()
    {
        MainController.MC.SetState(GameState.Loading);
        base.Start();

        MobileOrientation.Player();
        NextCharIndex = NextPoseIndex = -1;
        HelpPanel.Initialize("SMW-PrincessHelp");

        //Load Music and Audio
        MusicPanel.Initialize();
        StartCoroutine(MusicPanel.LoadMusic());

        //TODO: Move VideoDeck below these and set initial load to one video if only one in characters
        //Initialize Videoplayers, Pose Panel (empty), and Character Panel (selects & sets next)
        VideoDeck.Initialize(MainController.MC.MusicPlayer);
        VideoDeck.OnReady += OnLoadComplete;
        VideoDeck.OnCycleComplete += OnCycleComplete;
        VideoDeck.OnClipFailed += OnClipFailed;
        PosePanel.Initialize();
        CharCount = CharacterPanel.Initialize(); //Sets SelectedCharIndex


        CharacterPanel.SetNextCharacter(SelectedCharIndex, false);
        SetNextPoseIndex(0);
        PosePanel.OnSelectItem(NextPoseIndex, true); //Results in loading 1st video
    
        OnCycleComplete();
        SelectedCharIndex = -1;

        if(MobileLayout.Active && VideoControlsUI != null) { safeRoot = SafeAreaFitter.Apply(VideoControlsUI); }
        ApplyBackground();
        BuildMenuButton();
        lastPortrait = MobileOrientation.IsPortrait;
        AdjustForOrientation();
        if(MobileLayout.Active && lastPortrait) { SetPanelsVisible(false); }   //upright: start with the picture clear, the drawers can be pulled out
    }

    public void OnLoadComplete()
    {
        if(!MusicPanel.IsLoaded || !VideoDeck.IsLoaded) { return; }

        MainController.MC.SetState(GameState.Active);
        MusicPanel.PlayMusic();
        VideoDeck.PlayVideos();
        IsLoaded = true;
    }

    //--Going back to the menu, and turning the phone--
    private Button menuButton;
    private Button settingsButton;
    private Button fullscreenButton;   //computers only
    private PlaySettingsPanel settingsPanel;
    private RectTransform safeRoot;
    private int safeWidth, safeHeight;
    private Rect safeAreaSeen;
    private Transform UiParent => safeRoot != null ? (Transform)safeRoot : VideoControlsUI.transform;
    private CanvasScaler scaler;
    private Vector2 landscapeReference;
    private bool lastPortrait;

    //A gear button (settings) for everyone; phones also get a house button (back to the mod manager), computers use the Escape key
    private void BuildMenuButton()
    {
        if(VideoControlsUI == null) { return; }
        var font = VideoControlsUI.GetComponentInChildren<Text>(true)?.font;
        var apply = new System.Action(() => { ApplyBackground(); });
        var rows = new System.Collections.Generic.List<PlaySettingsPanel.Row>();
        System.Func<string> hint = null;
        if(MobileLayout.Active)
        {
            rows.Add(new PlaySettingsPanel.Row
            {
                Label = () => "Screen: " + MobileOrientation.Label(MobileOrientation.Saved),
                Click = () =>
                {
                    GameDataManager.GM.PlyrConfigData.PlayerOrientation = (int)MobileOrientation.Next(MobileOrientation.Saved);
                    GameDataManager.GM.SavePlyrCfgData();
                    MobileOrientation.Apply(MobileOrientation.Saved);
                    apply();
                }
            });
            rows.Add(new PlaySettingsPanel.Row
            {
                Label = () => "Picture: " + (VideoDeck.FillScreen ? "Fill the screen" : "Fit inside"),
                Click = () => VideoDeck.SetFill(!VideoDeck.FillScreen)
            });
            rows.Add(new PlaySettingsPanel.Row
            {
                Label = () => "Sound bar in portrait: " + RaiseNames[SoundBarRaise],
                Click = () =>
                {
                    GameDataManager.GM.PlyrConfigData.SoundBarRaise = (SoundBarRaise + 1) % RaiseNames.Length;
                    GameDataManager.GM.SavePlyrCfgData();
                }
            });
            hint = () => "Landscape and Portrait lock the screen; Follow the phone turns with it.\nYou can also pinch the picture to fill the screen or fit inside it.";
        }
        else if(ResolutionPicker != null)
        {
            //Computers: the window-size drop-down that sat at the top centre moves into this window
            var picker = ResolutionPicker.Dropdown;
            rows.Add(new PlaySettingsPanel.Row
            {
                Label = () => "Resolution",
                Widget = (RectTransform)picker.transform,
                OnShow = () => { picker.SetValueWithoutNotify(ResolutionChoices.IndexOf(GameDataManager.GM.PlyrConfigData.AspectResolution)); picker.RefreshShownValue(); }
            });
        }
        rows.AddRange(SettingsRows.Shared(apply));

        //Phones also get a house button (back to the mod manager); computers use the Escape key for that
        if(MobileLayout.Active) { menuButton = NewIconButton("MenuBtn", "Icons/home", font, "Menu", -60f, ReturnToMenu); }
        settingsButton = NewIconButton("SettingsBtn", "Icons/gear", font, "Settings", 60f, () => settingsPanel.Show());
        if(!MobileLayout.Active) { fullscreenButton = NewIconButton("FullscreenBtn", "Icons/fullscreen", font, "Full", -60f, ToggleFullscreen); }
        //The settings window covers the whole screen, so it hangs off the canvas rather than the safe-area holder
        settingsPanel = PlaySettingsPanel.Create(VideoControlsUI.transform, font, rows, hint);
        PositionTopButtons();
    }

    //Under the notch and clear of the drawers' tabs: upright the tabs sit at the top, so the buttons go just below them
    private void PositionTopButtons()
    {
        var y = MobileOrientation.IsPortrait ? -78f : -14f;
        foreach(var b in new[] { menuButton, settingsButton, fullscreenButton })
        {
            if(b == null) { continue; }
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }
    }

    //The area around the picture (bars when the video's shape differs from the window's) is black
    private void ApplyBackground()
    {
        var cam = Camera.main;
        if(cam != null) { cam.backgroundColor = Color.black; }
    }

    private Button NewIconButton(string name, string iconPath, Font font, string fallbackText, float x, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(UiParent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(x, -14f);
        rt.sizeDelta = new Vector2(96f, 72f);
        var image = go.AddComponent<Image>();
        image.color = new Color(0.96f, 0.8f, 0.25f, 0.95f);
        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        var brown = new Color(0.3f, 0.22f, 0.05f, 1f);
        var texture = Resources.Load<Texture2D>(iconPath);
        var iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(go.transform, false);
        var irt = (RectTransform)iconGo.transform;
        irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
        irt.anchoredPosition = Vector2.zero;
        if(texture != null)
        {
            irt.sizeDelta = new Vector2(50f, 50f);
            var icon = iconGo.AddComponent<Image>();
            icon.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            icon.color = brown;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }
        else
        {
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = new Vector2(8f, 4f); irt.offsetMax = new Vector2(-8f, -4f);
            var label = iconGo.AddComponent<Text>();
            label.font = font; label.text = fallbackText; label.color = brown; label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = 24; label.resizeTextForBestFit = true; label.resizeTextMinSize = 10; label.resizeTextMaxSize = 24;
            label.raycastTarget = false;
        }
        return button;
    }

    //Upright, the whole canvas gets smaller on screen, so its units are made bigger again to keep the buttons easy to hit;
    //the music bar is also narrowed to fit
    private void AdjustForOrientation()
    {
        if(!MobileLayout.Active) { return; }
        if(scaler == null && VideoControlsUI != null)
        {
            scaler = VideoControlsUI.GetComponent<CanvasScaler>();
            if(scaler != null) { landscapeReference = scaler.referenceResolution; }
        }
        var portrait = MobileOrientation.IsPortrait;
        if(scaler != null && landscapeReference.x > 0f)
        {
            scaler.referenceResolution = portrait ? new Vector2(1080f, 1920f) : landscapeReference;
        }
        var music = MusicPanel != null ? MusicPanel.transform as RectTransform : null;
        if(music != null) { music.localScale = portrait ? new Vector3(0.85f, 0.85f, 1f) : Vector3.one; }
    }

    //Back to the mod list without closing the app (the Escape key and the phone's back button do the same)
    public void ReturnToMenu()
    {
        if(HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }
        if(VideoControlsUI.gameObject.activeSelf) { VideoControlsUI.gameObject.SetActive(false); }
        MobileOrientation.Menu();   //the menu is landscape, so turn back before the scene changes
        MainController.MC.GoToScene("Title");
    }

    private void SetPanelsVisible(bool visible)
    {
        CharacterPanel.SetVisible(visible);
        PosePanel.SetVisible(visible);
        MusicPanel.SetVisible(visible);
    }

    //A pose was switched off or on: if the one lined up next is now off, line up another
    public void OnPoseEnabledChanged()
    {
        if(!PoseOn(CharacterPanel.NextVideoPaths, NextPoseIndex)) { SetNextPoseIndex(); }
        PosePanel.ApplyDisabledLook();
    }

    //A short message at the bottom of the screen
    private Text noticeText;
    private float noticeUntil;

    public void ShowNotice(string message)
    {
        if(noticeText == null && VideoControlsUI != null)
        {
            var font = VideoControlsUI.GetComponentInChildren<Text>(true)?.font;
            var go = new GameObject("Notice", typeof(RectTransform));
            go.transform.SetParent(UiParent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 165f);   //above the music bar
            rt.sizeDelta = new Vector2(1000f, 80f);
            var back = go.AddComponent<Image>();
            back.color = new Color(0.16f, 0.05f, 0.22f, 0.92f);
            back.raycastTarget = false;
            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)textGo.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(20f, 6f); trt.offsetMax = new Vector2(-20f, -6f);
            noticeText = textGo.AddComponent<Text>();
            noticeText.font = font; noticeText.fontSize = 26; noticeText.color = Color.white; noticeText.alignment = TextAnchor.MiddleCenter;
            noticeText.resizeTextForBestFit = true; noticeText.resizeTextMinSize = 12; noticeText.resizeTextMaxSize = 26;
            noticeText.raycastTarget = false;
        }
        if(noticeText == null) { return; }
        noticeText.text = message;
        noticeText.transform.parent.gameObject.SetActive(true);
        noticeUntil = Time.unscaledTime + 3.5f;
    }

    //Half Random and Light Random: decided once for each clip that ends, so the pose and character choices agree
    private bool poseRolledRandom;

    private void RollPoseMode()
    {
        var style = PosePanel.PlaybackStyle;
        poseRolledRandom = style == PlaybackStyle.Random || (PlaybackStyleInfo.IsMix(style) && UnityEngine.Random.value < PlaybackStyleInfo.RandomChance(style));
    }

    //Poses follow the order (Order, or a mixed style that did not roll "random" this time)
    private bool PoseUsesOrder => PosePanel.PlaybackStyle == PlaybackStyle.Order || (PlaybackStyleInfo.IsMix(PosePanel.PlaybackStyle) && !poseRolledRandom);

    private static bool PoseOn(List<string> clips, int index)
    {
        return index < 0 || index >= clips.Count || !DisabledPoses.IsDisabled(GameDataManager.GM.PlyrConfigData.DisabledPoseKeys, clips[index]);
    }

    //Current video just ended (or first cycle started)
    public void OnCycleComplete()
    {
        RollPoseMode();
        //Set ActiveCharIndex (ActivePoseCount) and ActivePoseIndex
        CharacterPanel.SetActivecharacter(NextCharIndex);
        ActivePoseIndex = NextPoseIndex;

        //If poses shown are for active character, update styling
        if(SelectedCharIndex == ActiveCharIndex || SelectedCharIndex == -1) {
            PosePanel.SetActivePose(ActivePoseIndex);
        }

        //Set NextCharacterIndex and NextPoseIndex
        OnToggleCharStyle();
    }

    public void OnToggleCharStyle()
    {
        var isCharChanged = false;

        if(PoseUsesOrder)
        {
            //Nothing left to play on this character (poses switched off are skipped), so move on to the next one
            var active = CharacterPanel.ActiveVideoPaths;
            if(PoseCycle.NextAfter(ActivePoseIndex, ActivePoseCount, i => PoseOn(active, i)) < 0) 
            {
                isCharChanged = CharacterPanel.SetNextCharacter(-1, false);
                //OnCharacterSelected(ActivePoseCount, false);
            }
            else {
                isCharChanged = CharacterPanel.SetNextCharacter(ActiveCharIndex, false);
            }
        }
        else {
            isCharChanged = CharacterPanel.SetNextCharacter(-1, false);
        }

        if(isCharChanged) {
            OnCharacterSelected(ActivePoseCount, false);
        }
        SetNextPoseIndex();
        // if(!CheckLooping()) {
            
        // }
        // SetNextPoseIndex(ActivePoseIndex >= NextPoseCount - 1 ? 0 : -1);
    }

    public void OnTogglePoseStyle()
    {
        //Changing how poses are picked must not move the character that is lined up next (that is the Char button's job);
        //only the next pose is picked again, from the character already lined up
        RollPoseMode();
        SetNextPoseIndex();
        PosePanel.StyleBtns((SelectedCharIndex == -1 || SelectedCharIndex == ActiveCharIndex), NextCharIndex == ActiveCharIndex);
        SelectedCharIndex = -1;
    }

    //Before this, NextCharIndex should be set!
    public void OnSetNextCharIndex()
    {
        SetNextPoseIndex();
    }

    public void SetNextPoseIndex(int index = -1)
    {
        if(index == -1)
        {
            index = ActivePoseIndex;
            var next = CharacterPanel.NextVideoPaths;
            if(PoseUsesOrder)
            {
                //The pose after this one (back to the first at the end), skipping poses the player switched off
                index = index >= ActivePoseCount - 1 ? 0 : index + 1;
                if(index >= NextPoseCount) { index = 0; }
                index = PoseCycle.NextEnabledCyclic(index, NextPoseCount, i => PoseOn(next, i));
            }
            else if(PosePanel.PlaybackStyle != PlaybackStyle.Loop)
            {
                index = PoseCycle.RandomEnabled(NextPoseCount, i => PoseOn(next, i), n => UnityEngine.Random.Range(0, n));
            }
            else if(index < NextPoseCount && !PoseOn(next, index))
            {
                //Looping on a pose the player just switched off, or a new character whose pose at this place is off
                index = PoseCycle.NextEnabledCyclic(index, NextPoseCount, i => PoseOn(next, i));
            }
        }
        if(index >= NextPoseCount) { index = 0; }

        NextPoseIndex = index;
        
        VideoDeck.LoadNextVideo(CharacterPanel.GetVideoPath(NextPoseIndex));

        if(SelectedCharIndex == ActiveCharIndex 
            || (SelectedCharIndex == -1 && NextCharIndex == ActiveCharIndex)) 
        { 
            PosePanel.SetNextPose(NextPoseIndex); 
        }
    }

    //Before this, SelectedCharIndex should be set!
    public void OnCharacterSelected(int poseCount, bool isManual = true)
    {
        if(isManual)
        {
            SelectedPoseCount = poseCount;
            PosePanel.CreatePoses(poseCount);
            PosePanel.StyleBtns(SelectedCharIndex == ActiveCharIndex, SelectedCharIndex == NextCharIndex);
        }
        else
        {
            PosePanel.CreatePoses(poseCount);
        }
    }

    //Set our next character based on the one currently selected
    public void OnPoseSelected(int index)
    {
        NextPoseIndex = index;
        CharacterPanel.SetNextCharacter(SelectedCharIndex > -1 ? SelectedCharIndex : ActiveCharIndex, false);
        PosePanel.StyleBtns(NextCharIndex == ActiveCharIndex, false);
        CharacterPanel.ClearSelectedItem();
        SelectedCharIndex = -1;
        VideoDeck.LoadNextVideo(CharacterPanel.GetVideoPath(NextPoseIndex));
        if(GameDataManager.GM.PlyrConfigData.SwitchOnClick) { VideoDeck.SwitchNow(); }
    }

    //A clip that cannot play is skipped by the deck; if it was the very first clip there is nothing to show
    private void OnClipFailed(string videoPath)
    {
        if(VideoDeck.IsLoaded) { return; }

        //Nothing can be shown, so go back to the menu and say why (the player's own message, plus the mod it was in)
        var clip = string.IsNullOrEmpty(videoPath) ? "a video" : System.IO.Path.GetFileName(videoPath);
        var folder = string.IsNullOrEmpty(videoPath) ? string.Empty : System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(videoPath) ?? string.Empty);
        StartupNotice.Pending = "The video " + clip + (folder.Length > 0 ? " (in " + folder + ")" : string.Empty) + " could not be played.\n\n" +
            (string.IsNullOrEmpty(VideoDeck.LastError) ? "The player gave no reason." : VideoDeck.LastError) +
            "\n\nIf the file is there, the phone may not support this video, or the app may not be allowed to read it.";
        MainController.MC.GoToScene("Title");
    }

    public bool CheckLooping()
    {
        return CharacterPanel.PlaybackStyle == PlaybackStyle.Loop && PosePanel.PlaybackStyle == PlaybackStyle.Loop;
    }

    public void SetVideoVolume(float volume)
    {
        VideoDeck.SetVolume(volume);
    }

    public void OnHelpClick()
    {
        HelpPanel.OnToggleHelp();
    }

    //--Player Input Events--
    override public void OnSwitchMusicPrev(CallbackContext context)
    {
        if(!context.performed || !IsLoaded) { return; }
        MusicPanel.NextMusicTrack(-1);
    }

    override public void OnSwitchMusicNext(CallbackContext context)
    {
        if(!context.performed || !IsLoaded) { return; }
        MusicPanel.NextMusicTrack(1);
    }

    override public void OnToggleMusic(CallbackContext context)
    {
        if(!context.performed || !IsLoaded) { return; }
        if(MainController.MC.MusicPlayer.volume == 0) {
            MusicPanel.RevertMusicVolume();
        } else {
            MusicPanel.SetMusicVolume(0);
        }
    }

    override public void OnToggleVideoSFX(CallbackContext context)
    {
        if(!context.performed || !IsLoaded) { return; }
        if(VideoDeck.GetVolume() == 0) {
            VideoDeck.RevertVolume();
        } else {
            VideoDeck.SetVolume(0);
        }
    }

    override public void OnHideUI(CallbackContext context)
    {
        if(!context.performed) { return; }
        ToggleUI();
    }

    private void ToggleUI()
    {
        if(HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }

        var value = !CharacterPanel.isActiveAndEnabled;
        CharacterPanel.gameObject.SetActive(value);
        PosePanel.gameObject.SetActive(value);
        MusicPanel.gameObject.SetActive(value);
        if(ResolutionPicker != null && !MobileLayout.Active) { ResolutionPicker.gameObject.SetActive(value); }
        if(menuButton != null) { menuButton.gameObject.SetActive(value); }
        if(settingsButton != null) { settingsButton.gameObject.SetActive(value); }
        if(fullscreenButton != null) { fullscreenButton.gameObject.SetActive(value); }
    }

    //Touch: a double tap on the picture (not on a button or list) hides or shows the controls, like the U key
    private const float DoubleTapSeconds = 0.35f;
    private const float DoubleTapRadius = 120f;
    private float lastTapTime = float.NegativeInfinity;
    private Vector2 lastTapPosition;

    //Two fingers: spreading them apart fills the screen with the picture, pinching them together shows it whole again
    private const float PinchOut = 1.2f;
    private const float PinchIn = 0.83f;
    private float pinchStartDistance;
    private bool pinching;
    private bool pinchHandled;

    private bool UpdatePinch(UnityEngine.InputSystem.Touchscreen touch)
    {
        var count = 0;
        Vector2 first = default, second = default;
        foreach(var t in touch.touches)
        {
            if(!t.press.isPressed) { continue; }
            if(count == 0) { first = t.position.ReadValue(); } else if(count == 1) { second = t.position.ReadValue(); }
            count++;
        }

        if(count < 2)
        {
            if(count == 0) { pinching = false; }
            return pinching;   //the second finger lifting first must not count as a tap
        }

        var distance = Vector2.Distance(first, second);
        if(!pinching)
        {
            pinching = true;
            pinchHandled = false;
            pinchStartDistance = distance;
            lastTapTime = float.NegativeInfinity;
        }
        else if(!pinchHandled && pinchStartDistance > 1f)
        {
            var ratio = distance / pinchStartDistance;
            if(ratio >= PinchOut) { VideoDeck.SetFill(true); pinchHandled = true; }
            else if(ratio <= PinchIn) { VideoDeck.SetFill(false); pinchHandled = true; }
        }
        return true;
    }

    //Phones held upright: the sound bar can be raised where rounded corners or the gesture bar clip it
    private static readonly string[] RaiseNames = { "Normal", "Higher", "Highest" };
    private const float RaiseStep = 70f;
    private static int SoundBarRaise => Mathf.Clamp(GameDataManager.GM.PlyrConfigData.SoundBarRaise, 0, RaiseNames.Length - 1);

    private void FitControls()
    {
        if(!IsLoaded) { return; }
        MusicPanel.SetLift(MobileLayout.Active && MobileOrientation.IsPortrait ? SoundBarRaise * RaiseStep : 0f);
        //Upright, the sound bar runs under the lists, so they end above it (landscape: it sits between them)
        var barTop = MobileOrientation.IsPortrait && MusicPanel.isActiveAndEnabled ? MusicPanel.TopOnScreen : 0f;
        CharacterPanel.FitTo(VideoDeck.PictureHeight, barTop);
        PosePanel.FitTo(VideoDeck.PictureHeight, barTop);
    }

    private void Update()
    {
        FitControls();
        if(MobileLayout.Active && MobileOrientation.IsPortrait != lastPortrait)
        {
            //The phone was turned: upright hides the drawers (there is no room), landscape brings them back
            lastPortrait = MobileOrientation.IsPortrait;
            if(!lastPortrait && MobileOrientation.Saved == PlayOrientation.Landscape) { MobileOrientation.Settle(); }
            AdjustForOrientation();
            PositionTopButtons();
            SetPanelsVisible(!lastPortrait);
        }
        if(noticeText != null && noticeText.transform.parent.gameObject.activeSelf && Time.unscaledTime > noticeUntil) { noticeText.transform.parent.gameObject.SetActive(false); }

        //Computers: a double click on the picture (not on a button or list) switches full screen on or off, like F11
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if(mouse != null && !MobileLayout.Active && mouse.leftButton.wasPressedThisFrame && mouse.clickCount.ReadValue() == 2 && !IsOverControl(mouse.position.ReadValue()))
        {
            ToggleFullscreen();
        }

        if(safeRoot != null && (Screen.width != safeWidth || Screen.height != safeHeight || Screen.safeArea != safeAreaSeen))
        {
            safeWidth = Screen.width; safeHeight = Screen.height; safeAreaSeen = Screen.safeArea;
            SafeAreaFitter.Refresh(safeRoot);
        }
        if(settingsPanel != null && settingsPanel.IsOpen) { return; }   //no gestures behind the settings window
        var touch = UnityEngine.InputSystem.Touchscreen.current;
        if(touch == null) { return; }
        if(UpdatePinch(touch)) { return; }
        if(!touch.primaryTouch.press.wasPressedThisFrame) { return; }

        var position = touch.primaryTouch.position.ReadValue();
        if(IsOverControl(position)) { lastTapTime = float.NegativeInfinity; return; }

        if(Time.unscaledTime - lastTapTime <= DoubleTapSeconds && (position - lastTapPosition).sqrMagnitude <= DoubleTapRadius * DoubleTapRadius)
        {
            lastTapTime = float.NegativeInfinity;
            ToggleUI();
        }
        else
        {
            lastTapTime = Time.unscaledTime;
            lastTapPosition = position;
        }
    }

    private static bool IsOverControl(Vector2 position)
    {
        if(UnityEngine.EventSystems.EventSystem.current == null) { return false; }
        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
        UnityEngine.EventSystems.EventSystem.current.RaycastAll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = position }, hits);
        foreach(var hit in hits)
        {
            if(hit.gameObject.GetComponentInParent<Selectable>() != null || hit.gameObject.GetComponentInParent<ScrollRect>() != null) { return true; }
        }
        return false;
    }

    override public void OnAnyKey(CallbackContext context)
    {
        if(!context.performed || !IsLoaded || !HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }
        HelpPanel.OnToggleHelp();
    } 


    override public void OnToggleHelp(CallbackContext context)
    {
        if(!context.performed || !IsLoaded || HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }
        HelpPanel.OnToggleHelp();
    } 

    override public void OnFullscreen(CallbackContext context)
    {
        if(!context.performed || IsSystemShortcut()) { return; }
        ToggleFullscreen();
    }

    private void ToggleFullscreen()
    {
        if(HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }
        MainController.MC.ToggleFullScreen(!Screen.fullScreen);
    }

    override public void OnEscape(CallbackContext context)
    {
        if(!context.performed || !IsLoaded) { return; }
        if(settingsPanel != null && settingsPanel.IsOpen) { settingsPanel.Hide(); return; }   //Escape / back closes the settings first
        ReturnToMenu();
    }
}