using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.InputSystem.InputAction;

//Parent controller for title screen (mod loading/config). Passes on inputs to relevant game objects
public class MenuController : InputController
{
    public SourcePanel SourcePanel;
    public ModPanel ModPanel;
    public MusicManagerPanel MusicPanel;
    public InputField PresetInputField;
    public HelpPanel HelpPanel;

    public Dropdown ResDropdown;
    public Toggle FullscreenToggle;
    public Dropdown DefaultCharStyleDD;
    public Dropdown DefaultPoseStyleDD;
    public Button ModsFolderBtn;
    public Button RefreshBtn;
    public Button GetModsBtn;
    public GetModsPanel GetModsPanel;

    private IFolderPicker FolderPicker;
    private ImportFlow importFlow;
    #if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidImportPicker openedPicker;
    private float nextOpenedCheck;
    #endif
    private Dropdown FpsDropdown;
    private const float FpsBoxWidth = 130f;

    private readonly string SPREADSHEET_URL = "https://docs.google.com/spreadsheets/d/1kAkBLDDOEF-v0_LPNFYi4IwR0NpWBF575WicjG6tEIw/";
    //private readonly string SPREADSHEET_URL = "https://docs.google.com/document/d/1FP3rpCCxqR_ar4e6-vXTJwo41zf72_0a5tq3VNmpg9Q/edit?usp=sharing";
    public bool IsUpdateDelegated = false;

    public static MenuController MenuCtrl;
    
    protected virtual void Awake()
    {
        //Singleton pattern
        if (MenuCtrl == null) {
            MenuCtrl = this;
        }
        else if (MenuCtrl != this) {
            Destroy(MenuCtrl);
            MenuCtrl = this;
        }     
    }

    override protected void Start() 
    {
        base.Start();
        CanvasContentCentering.Apply(GetComponentInChildren<Canvas>(true));
        StretchTitleBar();   //always, not only when wide at start: going full screen later can change the window's shape
        BuildFpsRow();
        MobileOrientation.Menu();
        if(MobileLayout.Active) { StartCoroutine(SettleOrientation()); }
        #if UNITY_STANDALONE || UNITY_EDITOR
            BuildExportButton();
        #endif
        if(MobileLayout.Active) { ApplyMobileMenu(); }

        HelpPanel.Initialize("SMW-MessageBlock");

        #if UNITY_STANDALONE || UNITY_EDITOR
            FolderPicker = gameObject.AddComponent<DesktopFolderPicker>();
            ModsFolderBtn.onClick.AddListener(OnOpenModsFolder);
        #elif UNITY_ANDROID
            ModsFolderBtn.onClick.AddListener(OnOpenModsFolder);
        #elif UNITY_IOS
            ModsFolderBtn.onClick.AddListener(OnShowModsFolder);
        #else
            ModsFolderBtn.gameObject.SetActive(false);
        #endif
        RefreshBtn.onClick.AddListener(OnRefreshMods);
        GetModsBtn.onClick.AddListener(GetModsPanel.Open);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        if(System.Environment.GetEnvironmentVariable("S4P_TEST_HIDE_MODSBTN") == "1") { ModsFolderBtn.gameObject.SetActive(false); }
#endif
        WidenTopButtons();
        BuildSettingsButton();
        UseIcon(RefreshBtn, "Icons/refresh", "RefreshIcon");
        UseIcon(SettingsBtn, "Icons/gear", "SettingsIcon");
        UseIcon(ModsFolderBtn, "Icons/folder", "FolderIcon");
        UseIcon(GetModsBtn, "Icons/download", "DownloadIcon");
        PackTopButtons();
        StyleTopButtons();

        if(GameDataManager.IsPlayerDataLoaded)
        {
            Initialize();
        }
        else
        {
            MainController.MC.UpdateDelegate += Initialize;
            IsUpdateDelegated = true;
        }
    }
    
    public void Initialize() 
    {
        if(IsUpdateDelegated)
        {
            MainController.MC.UpdateDelegate -= Initialize;
            IsUpdateDelegated = false;
        }

        MusicPanel.Initialize();
        ModPanel.Initialize();
        SourcePanel.Initialize();

        //The tick box was saved pointing at the scene's own MainController, which is thrown away when the menu is opened a
        //second time (the first one lives on), so after playing it did nothing. It gets a fresh link to the one that stays.
        FullscreenToggle.onValueChanged = new Toggle.ToggleEvent();
        FullscreenToggle.onValueChanged.AddListener(full => { MainController.MC.ToggleFullScreen(full); GameDataManager.GM.SavePlyrCfgData(); });
        ResDropdown.ClearOptions();
        ResDropdown.AddOptions(ResolutionChoices.Labels);
        ResDropdown.SetValueWithoutNotify(ResolutionChoices.IndexOf(GameDataManager.GM.PlyrConfigData.AspectResolution));
        ResDropdown.RefreshShownValue();
        FullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        wasFullScreen = Screen.fullScreen;
        SyncFpsDropdown();
        //Half Random and Light Random join Loop, Order and Random (the drop-down index is the saved value)
        foreach(var dropdown in new[] { DefaultCharStyleDD, DefaultPoseStyleDD })
        {
            dropdown.ClearOptions();
            dropdown.AddOptions(new System.Collections.Generic.List<string>(PlaybackStyleInfo.MenuLabels));
        }
        DefaultCharStyleDD.SetValueWithoutNotify((int)GameDataManager.GM.PlyrConfigData.CharPlaybackStyle);
        DefaultPoseStyleDD.SetValueWithoutNotify((int)GameDataManager.GM.PlyrConfigData.PosePlaybackStyle);
        DefaultCharStyleDD.RefreshShownValue();
        DefaultPoseStyleDD.RefreshShownValue();

        MainController.MC.GS_Current = GameState.Active;
        if(MobileLayout.Active) { StartCoroutine(DefaultMusicCopier.CopyOnce(OnRefreshMods)); }
        ShowStartupProblems();
    }

    private string shownProblemKey;

    //Problems found while loading: a first clip that would not play, or files the system will not let the app read
    private void ShowStartupProblems()
    {
        string text = null;
        if(!string.IsNullOrEmpty(StartupNotice.Pending))
        {
            text = StartupNotice.Pending;
            StartupNotice.Pending = null;
        }
        else if(SpriteLibrary.Unreadable.Count > 0)
        {
            var key = string.Join("|", SpriteLibrary.Unreadable);
            if(key == shownProblemKey) { return; }
            shownProblemKey = key;
            text = FileAccessMessage.Describe(SpriteLibrary.Unreadable);
        }
        if(text != null && !GetModsPanel.Dialog.IsOpen) { GetModsPanel.Dialog.Show("Problem with a mod", text, "OK", null); }
    }

    //Get Mods and Refresh are a little wider so they are easier to hit and notice; PackTopButtons then lines all three up
    private void WidenTopButtons()
    {
        void Widen(Button b, float width) { var rt = (RectTransform)b.transform; rt.sizeDelta = new Vector2(width, rt.sizeDelta.y); }
        foreach(var b in new[] { GetModsBtn, ModsFolderBtn, RefreshBtn }) { Widen(b, 80f); }   //symbols only now, so they can be narrow
    }

    private Button SettingsBtn;
    private PlaySettingsPanel settingsPanel;

    //A Settings button (a copy of Refresh) joins the top buttons; it opens the settings window
    private void BuildSettingsButton()
    {
        var copy = Instantiate(RefreshBtn.gameObject, RefreshBtn.transform.parent);
        copy.name = "SettingsBtn";
        SettingsBtn = copy.GetComponent<Button>();
        SettingsBtn.onClick = new Button.ButtonClickedEvent();   //the copy would otherwise keep Refresh's saved click handler
        SettingsBtn.onClick.AddListener(() =>
        {
            if(!GameDataManager.IsPlayerDataLoaded) { return; }
            if(settingsPanel == null)
            {
                var canvas = GetComponentInChildren<Canvas>(true).transform;
                var rows = SettingsRows.Menu(FolderRows(), () => { SyncFpsDropdown(); ModPanel.ApplyListStyle(); });
                rows.Add(SettingsRows.ResetToDefaults(ApplyDefaults));
                settingsPanel = PlaySettingsPanel.Create(canvas, RefreshBtn.GetComponentInChildren<Text>(true)?.font, rows, () => "Mods folder: " + GameDataManager.GM.GetModsPath());
            }
            settingsPanel.Show();
        });
    }

    //After a reset, the menu and the sound show the default choices straight away
    private void ApplyDefaults()
    {
        var config = GameDataManager.GM.PlyrConfigData;
        MainController.MC.MusicPlayer.volume = config.MusicVolume;
        MainController.MC.VoiceAudioPlayer.volume = config.VoiceVolume;
        if(Screen.fullScreen) { MainController.MC.ToggleFullScreen(false); }
        MainController.MC.SwitchResolution((int)config.AspectResolution);
        FullscreenToggle.SetIsOnWithoutNotify(false);
        wasFullScreen = false;
        ResDropdown.SetValueWithoutNotify(ResolutionChoices.IndexOf(config.AspectResolution));
        ResDropdown.RefreshShownValue();
        DefaultCharStyleDD.SetValueWithoutNotify((int)config.CharPlaybackStyle);
        DefaultPoseStyleDD.SetValueWithoutNotify((int)config.PosePlaybackStyle);
        DefaultCharStyleDD.RefreshShownValue();
        DefaultPoseStyleDD.RefreshShownValue();
        MobilePerformance.ApplyFrameRate();
        SyncFpsDropdown();
        ModPanel.ApplyListStyle();
    }

    //A button shows a symbol (white, from Resources/Icons) instead of its word
    private void UseIcon(Button button, string path, string iconName)
    {
        var texture = Resources.Load<Texture2D>(path);
        if(texture == null) { return; }   //the button keeps its word
        var label = button.GetComponentInChildren<Text>();
        if(label != null) { label.text = string.Empty; }

        var go = new GameObject(iconName, typeof(RectTransform));
        go.transform.SetParent(button.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(48f, 48f);
        var image = go.AddComponent<Image>();
        image.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    //The top buttons are bare symbols (no box); the symbol darkens when pointed at or pressed
    private void StyleTopButtons()
    {
        var tint = new Color(0.3f, 0.22f, 0.05f, 1f);   //dark brown, so the symbols read on the yellow bar
        foreach(var button in new[] { GetModsBtn, ModsFolderBtn, RefreshBtn, SettingsBtn })
        {
            var icon = button.transform.childCount > 0 ? button.transform.GetChild(button.transform.childCount - 1).GetComponent<Image>() : null;
            if(icon == null) { continue; }   //no symbol found: the button keeps its box and word
            var box = button.GetComponent<Image>();
            box.sprite = null;
            box.color = new Color(1f, 1f, 1f, 0f);   //invisible, but still catches the click
            icon.color = tint;
            button.targetGraphic = icon;
            button.transition = Selectable.Transition.ColorTint;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(0.8f, 0.8f, 0.8f, 1f); colors.pressedColor = new Color(0.55f, 0.55f, 0.55f, 1f);
            colors.selectedColor = Color.white; colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
            button.colors = colors;
        }
    }

    //The top-right buttons sit side by side from the right edge; a hidden one must not leave a gap
    private void PackTopButtons()
    {
        const float gap = 10f;
        var x = 0f;
        var first = true;
        foreach(var button in new[] { RefreshBtn, ModsFolderBtn, GetModsBtn, SettingsBtn })
        {
            if(!button.gameObject.activeSelf) { continue; }
            var rt = (RectTransform)button.transform;
            if(first) { x = rt.anchoredPosition.x; first = false; }
            else { rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y); }
            x -= rt.sizeDelta.x + gap;
        }
    }

    //On a wide screen the title bar and its buttons must reach the real screen edges, not just the edges of the centred content
    private void StretchTitleBar()
    {
        var canvasRoot = GetComponentInChildren<Canvas>(true).transform;
        var panel = FindDeep(canvasRoot, "TitlePanel") as RectTransform;
        if(panel == null) { return; }

        var height = panel.sizeDelta.y;
        panel.SetParent(canvasRoot, false);
        panel.SetAsFirstSibling();
        panel.anchorMin = new Vector2(0, 1); panel.anchorMax = new Vector2(1, 1); panel.pivot = new Vector2(0.5f, 1);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(0, height);
    }

    //The Mods Folder button opens the folder; importing files and choosing another folder are rows in the settings window
    private System.Collections.Generic.List<PlaySettingsPanel.Row> FolderRows()
    {
        var rows = new System.Collections.Generic.List<PlaySettingsPanel.Row>();
        #if UNITY_STANDALONE || UNITY_EDITOR || UNITY_ANDROID
            rows.Add(new PlaySettingsPanel.Row
            {
                Label = () => "Import mods or music files...",
                CloseFirst = true,
                Click = () =>
                {
                    importFlow = importFlow ?? new ImportFlow(GetModsPanel.Dialog, gameObject);
                    importFlow.Start();
                }
            });
        #endif
        #if UNITY_STANDALONE || UNITY_EDITOR
            rows.Add(new PlaySettingsPanel.Row { Label = () => "Choose mods folder...", CloseFirst = true, Click = OnChooseModsFolder });
        #endif
        return rows;
    }

    //After turning to landscape, let the menu follow the phone between the two landscape directions again
    private System.Collections.IEnumerator SettleOrientation()
    {
        for(var i = 0; i < 20 && MobileOrientation.IsPortrait; i++) { yield return new WaitForSeconds(0.1f); }
        yield return new WaitForSeconds(0.3f);
        MobileOrientation.Settle();
    }

    private bool wasFullScreen;

    //The tick box follows full screen however it was changed (the green window button, the player, a system shortcut)
    private void LateUpdate()
    {
        if(Screen.fullScreen == wasFullScreen) { return; }
        wasFullScreen = Screen.fullScreen;
        FullscreenToggle.SetIsOnWithoutNotify(wasFullScreen);
    }

    private ExportPanel exportPanel;
    private Button exportButton;

    //An Export button above Play, in the same column (a copy of Play); Play and Help shrink a little to make room
    private void BuildExportButton()
    {
        var root = GetComponentInChildren<Canvas>(true).transform;
        var play = FindDeep(root, "PlayBtn") as RectTransform;
        var help = FindDeep(root, "HelpBtn") as RectTransform;
        if(play == null) { return; }

        const float playHeight = 100f;
        const float exportHeight = 66f;
        const float gap = 8f;
        if(help != null) { help.sizeDelta = new Vector2(70f, 70f); }
        var oldWidth = play.sizeDelta.x;
        var oldHeight = play.sizeDelta.y;
        const float width = 250f;
        play.sizeDelta = new Vector2(width, playHeight);
        play.anchoredPosition += new Vector2((oldWidth - width) / 2f, (playHeight - oldHeight) / 2f);   //keeps its right and bottom edges where they were

        var copy = Instantiate(play.gameObject, play.parent);
        copy.name = "ExportBtn";
        copy.transform.SetSiblingIndex(play.GetSiblingIndex() + 1);   //drawn at Play's level, so pop-up backdrops dim it too
        var rt = (RectTransform)copy.transform;
        rt.sizeDelta = new Vector2(width, exportHeight);
        rt.anchoredPosition = new Vector2(play.anchoredPosition.x, play.anchoredPosition.y + playHeight / 2f + gap + exportHeight / 2f);
        exportButton = copy.GetComponent<Button>();
        var button = exportButton;
        button.onClick = new Button.ButtonClickedEvent();   //the copy would otherwise keep Play's saved click handler
        button.onClick.AddListener(OnExportVideo);
        var label = copy.GetComponentInChildren<Text>();
        if(label != null) { label.text = "Export"; }
    }

    //Mac test: join the selected characters' clips (and music) into one video, or one video per character
    private void OnExportVideo()
    {
        GameDataManager.GM.SetSelectedMods(SourcePanel.GetSelectedMods());
        GameDataManager.GM.SetSelectedMusic(SourcePanel.GetSelectedMusic());
        var mods = GameDataManager.GM.SelectedMods.Where(m => GameDataManager.GM.GetVideoPaths(m).Count > 0).ToList();
        if(mods.Count == 0)
        {
            GetModsPanel.Dialog.Show("Export video", "Select a character (and music, if you want it) in the list first. The selected characters need video files.", "OK", null);
            return;
        }
        var music = GameDataManager.GM.SelectedMusic.Where(n => !string.IsNullOrEmpty(n)).Select(n => GameDataManager.GM.GetMusicPath(n)).Where(System.IO.File.Exists).ToList();
        exportPanel = exportPanel != null ? exportPanel : ExportPanel.Create(GetModsPanel.Dialog);
        exportPanel.Open(mods, music);
    }

    private void OnOpenModsFolder()
    {
        #if UNITY_ANDROID && !UNITY_EDITOR
            OnShowModsFolder();
        #else
            var path = GameDataManager.GM.GetModsPath();
            System.IO.Directory.CreateDirectory(path);
            Application.OpenURL(new System.Uri(path.TrimEnd('/', '\\') + System.IO.Path.DirectorySeparatorChar).AbsoluteUri);
        #endif
    }

    //Android: tell the player where the mods folder is and offer to open it in the Files app
    private void OnShowModsFolder()
    {
        //iPhone and iPad: the folder is in the app's Documents, shown in the Files app under On My iPhone
        if(Application.platform == RuntimePlatform.IPhonePlayer)
        {
            GetModsPanel.Dialog.Show("Mods folder", "Put your mod folders (CHAR_...) here, then press Refresh:\n\nFiles > On My iPhone > Super4PUnity > mods", "OK", null);
            return;
        }
        var path = GameDataManager.GM.GetModsPath();
        var where = AndroidFolderLink.Friendly(path);
        GetModsPanel.Dialog.Show("Mods folder", "Put your mod folders (CHAR_...) here, then press Refresh:\n\n" + where,
            "Open in Files", () =>
            {
                if(!AndroidFiles.OpenFolder(path)) { GetModsPanel.Dialog.Show("Mods folder", "Open the Files app and go to:\n\n" + where, "OK", null); }
            },
            "Close", null);
    }

    //Display Settings gets a frame-rate choice (30 or 60) under the existing rows, built from copies of the Resolution row
    private void BuildFpsRow()
    {
        var root = GetComponentInChildren<Canvas>(true).transform;
        var resLabel = FindDeep(root, "ResLabel") as RectTransform;
        var fullscreenLabel = FindDeep(root, "FullscreenLabel") as RectTransform;
        if(resLabel == null || fullscreenLabel == null) { return; }

        //Phones hide the Resolution and Fullscreen rows, so FPS takes the first row; elsewhere it goes below Fullscreen
        var rowHeight = fullscreenLabel.anchoredPosition.y - resLabel.anchoredPosition.y;
        var offset = MobileLayout.Active ? 0f : rowHeight * 2f;

        var label = Instantiate(resLabel, resLabel.parent);
        label.name = "FpsLabel";
        label.anchoredPosition += new Vector2(0, offset);
        label.GetComponent<Text>().text = "FPS:";

        //The Resolution dropdown is a child of its label, so the copied label already carries its own copy of the dropdown
        FpsDropdown = label.GetComponentInChildren<Dropdown>(true);
        FpsDropdown.name = "FpsDropdown";
        FpsDropdown.onValueChanged = new Dropdown.DropdownEvent();   //the copy would otherwise keep the resolution dropdown's saved handler
        //"30 FPS" needs far less room than a resolution, so the box is narrower; its left edge stays lined up with the others
        var box = (RectTransform)FpsDropdown.transform;
        var left = box.anchoredPosition.x - box.pivot.x * box.sizeDelta.x;
        box.sizeDelta = new Vector2(FpsBoxWidth, box.sizeDelta.y);
        box.anchoredPosition = new Vector2(left + box.pivot.x * FpsBoxWidth, box.anchoredPosition.y);
        FpsDropdown.ClearOptions();
        FpsDropdown.AddOptions(new System.Collections.Generic.List<string> { "30", "60" });
        FpsDropdown.onValueChanged.AddListener(OnFpsChanged);   //its value is set in Initialize, once the saved settings are loaded
    }

    private void OnFpsChanged(int index)
    {
        GameDataManager.GM.PlyrConfigData.TargetFps = FrameRatePolicy.FromIndex(index);
        GameDataManager.GM.SavePlyrCfgData();
        MobilePerformance.ApplyFrameRate();
    }

    //Shows the frame rate actually in use (performance mode holds it at 30)
    private void SyncFpsDropdown()
    {
        if(FpsDropdown == null) { return; }
        FpsDropdown.SetValueWithoutNotify(FrameRatePolicy.IndexOf(MobilePerformance.CurrentFps));
        FpsDropdown.RefreshShownValue();
    }

    //Phone layout: the desktop window options (resolution, fullscreen) do not apply
    private void ApplyMobileMenu()
    {
        var root = GetComponentInChildren<Canvas>(true).transform;
        foreach(var name in new[] { "ResLabel", "FullscreenLabel" })
        {
            var t = FindDeep(root, name);
            if(t != null) { t.gameObject.SetActive(false); }
        }
        ResDropdown.gameObject.SetActive(false);
        FullscreenToggle.gameObject.SetActive(false);
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach(Transform child in parent)
        {
            if(child.name == name) { return child; }
            var found = FindDeep(child, name);
            if(found != null) { return found; }
        }
        return null;
    }

    public void OnChooseModsFolder()
    {
        if(FolderPicker == null || GameDataManager.GM == null) { return; }

        FolderPicker.Pick("Choose mods folder", GameDataManager.GM.GetModsPath(), path =>
        {
            GameDataManager.GM.SetModsPath(path);
            //Reload the title scene so mod, music and preset lists rebuild from the new folder
            MainController.MC.GoToScene("Title");
        });
    }

    public void OnRefreshMods()
    {
        if(GameDataManager.GM == null) { return; }

        GameDataManager.GM.RefreshMods();
        MainController.MC.GoToScene("Title");
    }

    public void OnLibraryLinkClick()
    {
        Application.OpenURL(SPREADSHEET_URL);
    }

    public void OnSetCharStyle(int value)
    {
        GameDataManager.GM.PlyrConfigData.CharPlaybackStyle = (PlaybackStyle)value;
    }

    public void OnSetPoseStyle(int value)
    {
        GameDataManager.GM.PlyrConfigData.PosePlaybackStyle = (PlaybackStyle)value;
    }

    public void OnPlay()
    {
        GameDataManager.GM.SetSelectedMods(SourcePanel.GetSelectedMods());
        GameDataManager.GM.SetSelectedMusic(SourcePanel.GetSelectedMusic());

        //A mod with no video files cannot be played; say what the folder actually holds instead of opening a blank screen
        var withoutVideos = GameDataManager.GM.SelectedMods.Where(m => GameDataManager.GM.GetVideoPaths(m).Count == 0).ToList();
        if(withoutVideos.Count > 0)
        {
            var first = "CHAR_" + withoutVideos[0];
            GetModsPanel.Dialog.Show("No videos found",
                "These mods have no video files (.mp4 or .m4v): " + string.Join(", ", withoutVideos.Take(4)) + "\n\n" + first + " holds: " +
                MediaFiles.Peek(GameDataManager.GM.GetModsPath() + "/" + first) + "\n\nCheck that the videos were copied into that folder.", "OK", null);
            return;
        }
        CheckAccessThenPlay();
    }

    //Every video of the selected mods must be readable (files copied in by other apps can be refused on Android).
    //The check runs off the main thread; a short message shows only if it takes a moment.
    private async void CheckAccessThenPlay()
    {
        var videos = GameDataManager.GM.SelectedMods.SelectMany(m => GameDataManager.GM.GetVideoPaths(m)).ToList();
        var check = System.Threading.Tasks.Task.Run(() => MediaFiles.Unreadable(videos));
        var shown = false;
        if(await System.Threading.Tasks.Task.WhenAny(check, System.Threading.Tasks.Task.Delay(250)) != check)
        {
            shown = true;
            GetModsPanel.Dialog.Show("Play", "Checking the video files...", null, null);
        }
        var unreadable = await check;
        if(shown) { GetModsPanel.Dialog.Hide(); }
        if(unreadable.Count > 0) { ShowNoFileAccess(unreadable); return; }

        ShowPinchTipThen(StartPlayback);
    }

    private void StartPlayback()
    {
        ModPanel.RemoveUnusedSprites();
        if(LinuxVideoPrep.Needed)
        {
            LinuxPlayFlow.Run(GetModsPanel.Dialog, GameDataManager.GM.SelectedMods, () => MainController.MC.GoToScene("Game"));
            return;
        }
        MainController.MC.GoToScene("Game");
    }

    //Phones: once per app launch, after Play, tell the player they can pinch to zoom (with a "don't remind me again" box)
    private static bool pinchTipShown;

    private void ShowPinchTipThen(System.Action next)
    {
        var config = GameDataManager.GM.PlyrConfigData;
        if(!MobileLayout.Active || pinchTipShown || config.PinchHintDismissed) { next(); return; }
        pinchTipShown = true;
        GetModsPanel.Dialog.ShowChecklist("Tip", "Pinch to zoom while a video plays.\nSpread to fill the screen, pinch in to fit it.",
            new[] { "Don't remind me again" }, "OK",
            ticked =>
            {
                if(ticked.Count > 0) { config.PinchHintDismissed = true; GameDataManager.GM.SavePlyrCfgData(); }
                next();
            }, null, null, initiallyTicked: false, optionalChecks: true);
    }

    private void ShowNoFileAccess(System.Collections.Generic.IReadOnlyList<string> unreadable)
    {
        var text = FileAccessMessage.Describe(unreadable);
        #if UNITY_ANDROID
            if(!AndroidFiles.HasAllFilesAccess())
            {
                GetModsPanel.Dialog.Show("Cannot read the videos", text + "\n\nOr press Allow access to let the app read all files, then press Play again.",
                    "Allow access", () =>
                    {
                        if(!AndroidFiles.OpenAllFilesAccessSettings()) { GetModsPanel.Dialog.Show("Allow access", "Open Settings > Apps > Super4PUnity > Permissions > Files and media, and allow access to all files.", "OK", null); }
                    }, "Close", null);
                return;
            }
        #endif
        GetModsPanel.Dialog.Show("Cannot read the videos", text, "OK", null);
    }

    private void Update()
    {
        CheckOpenedFiles();
        //Export needs a selected character but, unlike Play, not music
        if(exportButton != null && SourcePanel != null) { exportButton.interactable = SourcePanel.HasSelectedMods; }
    }

    //Android: a .zip/.rar opened with this app (or shared to it) starts the import confirmation
    private void CheckOpenedFiles()
    {
        #if UNITY_ANDROID && !UNITY_EDITOR
            //Cheap once a second: the plugin handles each opening intent only once (also covers the app being brought to the front by "Open with")
            if(Time.unscaledTime >= nextOpenedCheck)
            {
                nextOpenedCheck = Time.unscaledTime + 1f;
                if(openedPicker == null) { openedPicker = ImportPickers.Create(gameObject) as AndroidImportPicker; }
                openedPicker?.CheckOpenedFile();
            }
            if(AndroidImportPicker.Opened.TryPeek(out _) && !GetModsPanel.Dialog.IsOpen && AndroidImportPicker.Opened.TryDequeue(out var paths))
            {
                importFlow = importFlow ?? new ImportFlow(GetModsPanel.Dialog, gameObject);
                importFlow.StartWithPaths(paths);
            }
        #endif
    }

    public void OnHelpClick()
    {
        HelpPanel.OnToggleHelp();
    }

    //The drop-down reports its position in the list, not the saved size
    public void SwitchResolution(int index)
    {
        MainController.MC.SwitchResolution((int)ResolutionChoices.At(index));
    }

    //Typing in a text box must not trigger single-key shortcuts (help, fullscreen, escape)
    private bool IsTyping => PresetInputField.isFocused || ModPanel.SearchInput.isFocused || GetModsPanel.IsTyping;

    //--Player Input Events--
    override public void OnAnyKey(CallbackContext context)
    {
        if(!context.performed || !HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }
        HelpPanel.OnToggleHelp();
    } 

    override public void OnToggleHelp(CallbackContext context)
    {
        if(!context.performed || IsTyping || HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }
        OnHelpClick();
    } 

    override public void OnFullscreen(CallbackContext context)
    {
        if(!context.performed || IsTyping || IsSystemShortcut() || HelpPanel.IsHelpOpen || !HelpPanel.IsHelpTransitionComplete) { return; }
        //Goes by what the window is now: the green button or the player may have changed it without the tick box knowing
        var full = !Screen.fullScreen;
        FullscreenToggle.SetIsOnWithoutNotify(full);
        MainController.MC.ToggleFullScreen(full);
        GameDataManager.GM.SavePlyrCfgData();
    } 

    override public void OnEscape(CallbackContext context)
    {
        if(!context.performed || IsTyping) { return; }
        if(GetModsPanel.Dialog.IsOpen) { return; }
        if(GetModsPanel.IsOpen) { GetModsPanel.Close(); return; }
        Application.Quit();
    }
}