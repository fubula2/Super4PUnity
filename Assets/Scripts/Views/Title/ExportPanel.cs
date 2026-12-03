using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

//"Export video": joins the selected characters' clips into one mp4 (or one per character), with a mixer for the sound effects
//and the music, encoding options, and an order screen. Built in code from copies of the Dialog's pieces so it matches the other
//pop-ups. Mac test version.
public class ExportPanel : MonoBehaviour
{
    private enum Mode { Setup, Order, Working, Result }

    private class CharEntry
    {
        public string Name;      //folder name without CHAR_
        public string Short;     //what the icon is filed under
        public List<string> Clips = new List<string>();
    }

    private Dialog dialog;
    private GameObject root;
    private RectTransform box;
    private Text title, body, clipLabel, musicLabel;
    private Slider clipSlider, musicSlider;
    private Button buttonA, buttonB, buttonC;
    private Text labelA, labelB, labelC;
    private Image barFill;
    private GameObject mixer, bar, options, orderView, resultRow;
    private Button resultModeButton, orderButton, codecButton, sizeButton, audioButton, encoderButton;
    private RectTransform orderContent;
    private Color buttonColor, buttonLabelColor;

    private Mode mode;
    private List<CharEntry> chars = new List<CharEntry>();
    private List<string> music = new List<string>();
    private bool separate;                       //one video per character
    private List<ClipInfo> probed;               //null while the clips are being read
    private string toolError;
    private HashSet<string> encoderNames = new HashSet<string>();

    private VideoCodecKind codec;
    private AudioCodecKind audioCodec;
    private bool gpu;
    private int targetHeight;                    //0 = original

    private ExportRunner runner;
    private CancellationTokenSource cts;
    private string lastOutput;
    private bool lastWasSeparate;

    private static readonly Color Red = new Color(0.85f, 0.12f, 0.12f, 1f);
    private static readonly Color Yellow = new Color(0.96f, 0.8f, 0.25f, 1f);
    private static readonly Color Dark = new Color(0.1f, 0.03f, 0.14f, 1f);

    public static ExportPanel Create(Dialog dialog)
    {
        var holder = dialog.Root.transform.parent;
        var go = new GameObject("ExportPanel", typeof(RectTransform));
        go.transform.SetParent(holder, false);
        var panel = go.AddComponent<ExportPanel>();
        panel.Build(dialog);
        return panel;
    }

    public bool IsOpen => root != null && root.activeSelf;

    //Opens with the selected characters (in list order) and music
    public void Open(List<string> characterNames, List<string> musicPaths)
    {
        if(mode == Mode.Working && runner != null && !runner.Done) { root.SetActive(true); root.transform.SetAsLastSibling(); return; }   //still encoding: just show it again

        chars = characterNames.Select(n => new CharEntry
        {
            Name = n, Short = n.Substring(n.LastIndexOf('_') + 1), Clips = GameDataManager.GM.GetVideoPaths(n)
        }).Where(c => c.Clips.Count > 0).ToList();
        music = musicPaths;
        separate = false;
        probed = null;
        toolError = null;
        LoadSavedChoices();

        ExportRunner.AppDirs = ToolDirs();
        var ffprobe = ExportRunner.FindTool("ffprobe");
        var ffmpeg = ExportRunner.FindTool("ffmpeg");
        if(ffmpeg == null || ffprobe == null) { toolError = ExportToolPaths.InstallHint(ExportRunner.Os); }
        else
        {
            var allClips = chars.SelectMany(c => c.Clips).ToList();
            Task.Run(() =>
            {
                try
                {
                    encoderNames = ExportRunner.Encoders(ffmpeg);
                    probed = ExportRunner.Probe(ffprobe, allClips, null, CancellationToken.None);
                }
                catch(Exception e) { toolError = "Could not read the clips: " + e.Message; probed = new List<ClipInfo>(); }
            });
        }
        ShowSetup();
        root.transform.SetAsLastSibling();
        root.SetActive(true);
    }

    //Folders where a copy of ffmpeg can sit next to the game or in the mods folder
    private static string[] ToolDirs()
    {
        var dirs = new List<string>();
        try { dirs.Add(Path.Combine(GameDataManager.GM.GetModsPath(), ".tools", "ffmpeg")); } catch(Exception) { }
        var app = Directory.GetParent(Application.dataPath);
        if(app != null)
        {
            dirs.Add(Path.Combine(app.FullName, "ffmpeg"));
            dirs.Add(Path.Combine(app.FullName, "ffmpeg", "bin"));
            dirs.Add(app.FullName);
        }
        return dirs.ToArray();
    }

    //--Saved choices--
    private void LoadSavedChoices()
    {
        var c = GameDataManager.GM.PlyrConfigData;
        clipSlider.SetValueWithoutNotify(c.ExportSaved ? c.ExportClipVolume : 1f);
        musicSlider.SetValueWithoutNotify(c.ExportSaved ? c.ExportMusicVolume : 1f);
        codec = c.ExportSaved ? (VideoCodecKind)Mathf.Clamp(c.ExportVideoCodec, 0, 2) : VideoCodecKind.H264;
        audioCodec = c.ExportSaved ? (AudioCodecKind)Mathf.Clamp(c.ExportAudioCodec, 0, 2) : AudioCodecKind.Aac;
        gpu = c.ExportSaved ? c.ExportGpu : true;
        targetHeight = c.ExportSaved ? c.ExportHeight : 0;
    }

    private void SaveChoices(string folder)
    {
        var c = GameDataManager.GM.PlyrConfigData;
        c.ExportSaved = true;
        c.ExportClipVolume = clipSlider.value;
        c.ExportMusicVolume = musicSlider.value;
        c.ExportVideoCodec = (int)codec;
        c.ExportAudioCodec = (int)audioCodec;
        c.ExportGpu = gpu;
        c.ExportHeight = targetHeight;
        if(!string.IsNullOrEmpty(folder)) { c.ExportFolder = folder; }
        GameDataManager.GM.SavePlyrCfgData();
    }

    //--Building the pieces--
    private void Build(Dialog d)
    {
        dialog = d;
        root = gameObject;
        var rt = (RectTransform)root.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;

        var dimSource = d.Root.transform.Find("Dim");
        if(dimSource != null) { var dim = Instantiate(dimSource.gameObject, root.transform); dim.name = "Dim"; dim.SetActive(true); }

        var boxSource = d.Root.transform.Find("Box");
        box = new GameObject("Box", typeof(RectTransform)).GetComponent<RectTransform>();
        box.SetParent(root.transform, false);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(1100f, 820f);
        var boxImage = box.gameObject.AddComponent<Image>();
        var sourceImage = boxSource != null ? boxSource.GetComponent<Image>() : null;
        if(sourceImage != null) { boxImage.sprite = sourceImage.sprite; boxImage.type = sourceImage.type; boxImage.color = sourceImage.color; }
        else { boxImage.color = new Color(0.16f, 0.05f, 0.22f, 1f); }

        title = Clone(d.TitleText, box, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -24), new Vector2(-60, 60), new Vector2(0, 1));
        body = Clone(d.BodyText, box, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -92), new Vector2(-60, 120), new Vector2(0, 1));
        body.resizeTextForBestFit = true; body.resizeTextMinSize = 14; body.resizeTextMaxSize = 22;
        body.horizontalOverflow = HorizontalWrapMode.Wrap; body.verticalOverflow = VerticalWrapMode.Truncate;

        buttonA = Instantiate(d.ButtonA, box); buttonB = Instantiate(d.ButtonB, box); buttonC = Instantiate(d.ButtonA, box);
        labelA = buttonA.GetComponentInChildren<Text>(); labelB = buttonB.GetComponentInChildren<Text>(); labelC = buttonC.GetComponentInChildren<Text>();
        buttonColor = buttonA.GetComponent<Image>().color;
        buttonLabelColor = labelA.color;

        //The setup page
        mixer = NewGroup("Mixer", box, -300f, 170f);
        clipLabel = Clone(d.BodyText, (RectTransform)mixer.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, 40), new Vector2(0, 1));
        clipSlider = NewSlider((RectTransform)mixer.transform, -44f);
        musicLabel = Clone(d.BodyText, (RectTransform)mixer.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -90), new Vector2(0, 40), new Vector2(0, 1));
        musicSlider = NewSlider((RectTransform)mixer.transform, -134f);
        foreach(var l in new[] { clipLabel, musicLabel }) { l.alignment = TextAnchor.MiddleLeft; l.resizeTextForBestFit = false; l.fontSize = 24; l.verticalOverflow = VerticalWrapMode.Overflow; }
        clipSlider.onValueChanged.AddListener(_ => UpdateLabels());
        musicSlider.onValueChanged.AddListener(_ => UpdateLabels());

        resultRow = NewGroup("ResultRow", box, -225f, 60f);
        resultModeButton = NewCycle((RectTransform)resultRow.transform, -250f, 560f, () => { separate = !separate; RefreshOptions(); });
        orderButton = NewCycle((RectTransform)resultRow.transform, 260f, 360f, ShowOrder);

        options = NewGroup("Options", box, -500f, 140f);
        codecButton = NewCycle((RectTransform)options.transform, -255f, 490f, CycleCodec, 0f);
        sizeButton = NewCycle((RectTransform)options.transform, 255f, 490f, CycleSize, 0f);
        audioButton = NewCycle((RectTransform)options.transform, -255f, 490f, CycleAudio, -76f);
        encoderButton = NewCycle((RectTransform)options.transform, 255f, 490f, CycleEncoder, -76f);

        //The order page
        orderView = new GameObject("OrderView", typeof(RectTransform));
        orderView.transform.SetParent(box, false);
        var orv = (RectTransform)orderView.transform;
        orv.anchorMin = new Vector2(0, 1); orv.anchorMax = new Vector2(1, 1); orv.pivot = new Vector2(0.5f, 1f);
        orv.anchoredPosition = new Vector2(0, -170); orv.sizeDelta = new Vector2(-60, 520);
        BuildOrderScroll(orv);

        //The working page
        bar = new GameObject("Bar", typeof(RectTransform));
        bar.transform.SetParent(box, false);
        var brt = (RectTransform)bar.transform;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0, -300); brt.sizeDelta = new Vector2(960, 40);
        bar.AddComponent<Image>().color = Dark;
        var fill = new GameObject("Fill", typeof(RectTransform));
        fill.transform.SetParent(bar.transform, false);
        var frt = (RectTransform)fill.transform;
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = new Vector2(3, 3); frt.offsetMax = new Vector2(-3, -3);
        barFill = fill.AddComponent<Image>();
        barFill.color = Yellow;
        ShowProgress(0f);

        root.SetActive(false);
    }

    //The yellow part is stretched to the fraction done (a "filled" image without a sprite always draws full)
    private void ShowProgress(float fraction)
    {
        var rt = barFill.rectTransform;
        rt.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        barFill.enabled = fraction > 0.005f;
    }

    private static Text Clone(Text source, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        var text = Instantiate(source, parent);
        var rt = (RectTransform)text.transform;
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
        text.gameObject.SetActive(true);
        return text;
    }

    private static GameObject NewGroup(string name, Transform parent, float y, float height)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, y); rt.sizeDelta = new Vector2(-60, height);
        return go;
    }

    //A button that changes its own text when pressed (cycling through choices)
    private Button NewCycle(RectTransform parent, float x, float width, Action onClick, float y = 0f)
    {
        var b = Instantiate(dialog.ButtonA, parent);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(width, 60f);
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => onClick());
        var l = b.GetComponentInChildren<Text>();
        l.resizeTextForBestFit = true; l.resizeTextMinSize = 12; l.resizeTextMaxSize = 20;
        var lrt = l.rectTransform;   //keep the text clear of the corner screws
        lrt.offsetMin = new Vector2(34f, lrt.offsetMin.y); lrt.offsetMax = new Vector2(-34f, lrt.offsetMax.y);
        b.gameObject.SetActive(true);
        return b;
    }

    private static Slider NewSlider(Transform parent, float y)
    {
        var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, y); rt.sizeDelta = new Vector2(0, 36);
        var slider = go.GetComponent<Slider>();
        slider.minValue = 0f; slider.maxValue = 2f; slider.value = 1f;
        foreach(var image in go.GetComponentsInChildren<Image>(true))
        {
            if(image.name == "Background") { image.color = Dark; }
            else if(image.name == "Fill") { image.color = Yellow; }
            else if(image.name == "Handle") { image.color = Color.white; ((RectTransform)image.transform).sizeDelta = new Vector2(30, 0); }
        }
        return slider;
    }

    private void BuildOrderScroll(RectTransform parent)
    {
        var scroll = DefaultControls.CreateScrollView(new DefaultControls.Resources());
        scroll.transform.SetParent(parent, false);
        var srt = (RectTransform)scroll.transform;
        srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
        scroll.GetComponent<Image>().color = new Color(0.1f, 0.03f, 0.14f, 0.9f);
        var rect = scroll.GetComponent<ScrollRect>();
        rect.horizontal = false;
        rect.scrollSensitivity = 30f;
        rect.horizontalScrollbar = null;
        var hbar = scroll.transform.Find("Scrollbar Horizontal");
        if(hbar != null) { Destroy(hbar.gameObject); }
        orderContent = rect.content;
        orderContent.anchorMin = new Vector2(0, 1); orderContent.anchorMax = new Vector2(1, 1); orderContent.pivot = new Vector2(0.5f, 1f);
        orderContent.anchoredPosition = Vector2.zero;
    }

    //--Setup page--
    private ClipInfo Largest => probed != null && probed.Count > 0 ? ExportSizes.Largest(probed) : null;

    private IReadOnlyList<int> HeightChoices => Largest != null ? ExportSizes.HeightOptions(Largest.Height) : new[] { 0 };

    private void ShowSetup()
    {
        mode = Mode.Setup;
        title.text = "Export video";
        mixer.SetActive(true);
        bar.SetActive(false);
        orderView.SetActive(false);
        options.SetActive(true);
        resultRow.SetActive(chars.Count > 1);
        UpdateLabels();
        RefreshOptions();
        Bind(buttonA, labelA, "Export...", OnExportClicked, false);
        Bind(buttonB, labelB, "Cancel", Close, true);
        buttonC.gameObject.SetActive(false);
        Place(-170f, 170f, 0f);
        if(toolError != null)
        {
            Bind(buttonC, labelC, "Get ffmpeg", () => Application.OpenURL(ExportToolPaths.DownloadUrl), false);
            Place(-330f, 330f, 0f);
            ((RectTransform)buttonC.transform).anchoredPosition = new Vector2(0f, 30f);
        }
    }

    private void RefreshOptions()
    {
        var available = encoderNames;
        var hasGpu = ExportEncoders.HasGpu(available);
        if(!hasGpu) { gpu = false; }
        var codecs = ExportEncoders.AvailableCodecs(gpu, available);
        if(codecs.Count > 0 && !codecs.Contains(codec)) { codec = codecs[0]; }
        var audios = ExportEncoders.AvailableAudio(available);
        if(audios.Count > 0 && !audios.Contains(audioCodec)) { audioCodec = audios[0]; }
        var heights = HeightChoices;
        if(!heights.Contains(targetHeight)) { targetHeight = heights[0] == (Largest?.Height ?? 0) ? 0 : heights[0]; }
        if(targetHeight == Largest?.Height) { targetHeight = 0; }

        SetLabel(codecButton, "Video: " + ExportEncoders.Label(codec));
        SetLabel(audioButton, "Sound: " + ExportEncoders.Label(audioCodec));
        SetLabel(encoderButton, gpu ? "Encoder: GPU (fast)" : "Encoder: CPU (slow, smaller)");
        encoderButton.interactable = hasGpu;
        SetLabel(sizeButton, "Size: " + SizeText());
        SetLabel(resultModeButton, separate ? "Result: one video per character" : "Result: all in one video");
        SetLabel(orderButton, "Order...");
        orderButton.gameObject.SetActive(!separate && chars.Count > 1);
        resultRow.SetActive(mode == Mode.Setup && chars.Count > 1);
        buttonA.interactable = probed != null && probed.Count > 0 && toolError == null && codecs.Count > 0;
        UpdateSummary();
    }

    private string SizeText()
    {
        var big = Largest;
        if(big == null) { return "reading clips..."; }
        var size = ExportSizes.For(big, targetHeight);
        return ExportSizes.Label(size.Width, size.Height) + (targetHeight == 0 ? " (original)" : string.Empty);
    }

    private void UpdateSummary()
    {
        if(mode != Mode.Setup) { return; }
        var clipCount = chars.Sum(c => c.Clips.Count);
        var text = clipCount + (clipCount == 1 ? " clip" : " clips") + " from " + chars.Count + (chars.Count == 1 ? " character" : " characters");
        if(toolError != null) { text += "\n" + toolError; }
        else if(probed == null) { text += "   -   reading the clips..."; }
        else if(probed.Count > 0)
        {
            var seconds = VideoExport.TotalSeconds(probed);
            var big = Largest;
            var size = ExportSizes.For(big, targetHeight);
            var fps = Math.Min(120, probed.Max(c => c.Fps));
            text += "   -   length " + VideoExport.FormatLength(seconds) + "   -   ~" + ExportNames.FormatSize(ExportNames.EstimateBytes(seconds, size.Width, size.Height, fps, codec, gpu));
            if(seconds > 1800) { text += "\nThat is a long video; encoding may take a while."; }
        }
        text += "\nMusic: " + (music.Count > 0 ? string.Join(", ", music.Take(3).Select(Path.GetFileNameWithoutExtension)) + (music.Count > 3 ? " and " + (music.Count - 3) + " more" : string.Empty) : "none selected");
        body.text = text;
    }

    private void UpdateLabels()
    {
        clipLabel.text = "Sound effects   " + Mathf.RoundToInt(clipSlider.value * 100f) + "%";
        musicSlider.interactable = music.Count > 0;
        musicLabel.text = music.Count > 0 ? "Music   " + Mathf.RoundToInt(musicSlider.value * 100f) + "%" : "Music   (none selected)";
    }

    private static void SetLabel(Button b, string text) { b.GetComponentInChildren<Text>().text = text; }

    private void CycleCodec()
    {
        var list = ExportEncoders.AvailableCodecs(gpu, encoderNames);
        if(list.Count == 0) { return; }
        codec = list[(Mathf.Max(0, list.ToList().IndexOf(codec)) + 1) % list.Count];
        RefreshOptions();
    }

    private void CycleAudio()
    {
        var list = ExportEncoders.AvailableAudio(encoderNames);
        if(list.Count == 0) { return; }
        audioCodec = list[(Mathf.Max(0, list.ToList().IndexOf(audioCodec)) + 1) % list.Count];
        RefreshOptions();
    }

    private void CycleEncoder()
    {
        gpu = !gpu;
        RefreshOptions();
    }

    private void CycleSize()
    {
        var heights = HeightChoices;
        var current = targetHeight == 0 ? heights[0] : targetHeight;
        var next = heights[(Mathf.Max(0, heights.ToList().IndexOf(current)) + 1) % heights.Count];
        targetHeight = next == heights[0] ? 0 : next;
        RefreshOptions();
    }

    //--Order page--
    private void ShowOrder()
    {
        mode = Mode.Order;
        title.text = "Order of the characters";
        body.text = "Top to bottom is the playing order.";
        mixer.SetActive(false); options.SetActive(false); resultRow.SetActive(false); bar.SetActive(false);
        orderView.SetActive(true);
        buttonA.gameObject.SetActive(false);
        Bind(buttonB, labelB, "Done", ShowSetup, false);
        buttonC.gameObject.SetActive(false);
        Place(0f, 0f, 0f);
        RebuildOrderRows();
    }

    private void RebuildOrderRows()
    {
        foreach(Transform child in orderContent) { Destroy(child.gameObject); }
        const float rowHeight = 84f;
        for(var i = 0; i < chars.Count; i++)
        {
            var index = i;
            var row = new GameObject("Row" + i, typeof(RectTransform));
            row.transform.SetParent(orderContent, false);
            var rrt = (RectTransform)row.transform;
            rrt.anchorMin = new Vector2(0, 1); rrt.anchorMax = new Vector2(1, 1); rrt.pivot = new Vector2(0.5f, 1f);
            rrt.anchoredPosition = new Vector2(0, -i * rowHeight); rrt.sizeDelta = new Vector2(0, rowHeight - 6f);
            if(i % 2 == 0) { row.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.06f); }

            Label(row.transform, (i + 1).ToString(), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(50f, 60f), TextAnchor.MiddleCenter, 26);
            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(row.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f); irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(80f, 0f); irt.sizeDelta = new Vector2(68f, 68f);
            var sprite = SpriteLibrary.SL != null ? SpriteLibrary.SL.GetSpriteByName(chars[i].Short) : null;
            var image = iconGo.AddComponent<Image>();
            image.preserveAspect = true;
            if(sprite != null) { image.sprite = sprite; } else { image.color = new Color(1f, 1f, 1f, 0.12f); }

            var name = Label(row.transform, chars[i].Name + "\n" + chars[i].Clips.Count + (chars[i].Clips.Count == 1 ? " clip" : " clips") + "  -  " + Path.GetFileName(chars[i].Clips[0]),
                new Vector2(0f, 0.5f), new Vector2(165f, 0f), new Vector2(560f, 70f), TextAnchor.MiddleLeft, 20);
            name.verticalOverflow = VerticalWrapMode.Truncate;

            var up = NewSmall(row.transform, "Up", -190f, () => { Swap(index, index - 1); }, index > 0);
            var down = NewSmall(row.transform, "Down", -80f, () => { Swap(index, index + 1); }, index < chars.Count - 1);
        }
        orderContent.sizeDelta = new Vector2(0, chars.Count * rowHeight);
    }

    private Text Label(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, TextAnchor align, int fontSize)
    {
        var t = Clone(dialog.BodyText, (RectTransform)parent, anchor, anchor, pos, size, new Vector2(0f, 0.5f));
        t.text = text; t.alignment = align; t.resizeTextForBestFit = false; t.fontSize = fontSize;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private Button NewSmall(Transform parent, string name, float x, Action onClick, bool enabled)
    {
        var b = Instantiate(dialog.ButtonA, parent);
        b.name = name;
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f); rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(90f, 54f);
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => onClick());
        var l = b.GetComponentInChildren<Text>();
        //A flat button with an arrow (the usual button picture has rivets); without the arrow picture the word stays
        var box = b.GetComponent<Image>();
        box.sprite = null;
        var texture = Resources.Load<Texture2D>("Icons/arrow");
        if(texture == null) { l.text = name; }
        else
        {
            l.text = string.Empty;
            var go = new GameObject("Arrow", typeof(RectTransform));
            go.transform.SetParent(b.transform, false);
            var art = (RectTransform)go.transform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(38f, 38f);
            art.localRotation = Quaternion.Euler(0f, 0f, name == "Down" ? 180f : 0f);
            var arrow = go.AddComponent<Image>();
            arrow.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            arrow.color = new Color(0.34f, 0.25f, 0.03f, enabled ? 1f : 0.45f);
            arrow.raycastTarget = false;
        }
        b.interactable = enabled;
        b.gameObject.SetActive(true);
        return b;
    }

    private void Swap(int a, int b)
    {
        if(a < 0 || b < 0 || a >= chars.Count || b >= chars.Count) { return; }
        var t = chars[a]; chars[a] = chars[b]; chars[b] = t;
        RebuildOrderRows();
    }

    //--Buttons--
    private void Place(float a, float b, float c)
    {
        foreach(var (button, x) in new[] { (buttonA, a), (buttonB, b), (buttonC, c) })
        {
            var rt = (RectTransform)button.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, 30f);
        }
    }

    private void Bind(Button button, Text label, string text, Action onClick, bool red)
    {
        button.gameObject.SetActive(true);
        button.interactable = true;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => onClick());
        label.text = text;
        button.GetComponent<Image>().color = red ? Red : buttonColor;
        label.color = red ? Color.white : buttonLabelColor;
    }

    //--Exporting--
    private void OnExportClicked()
    {
        if(probed == null || probed.Count == 0) { return; }
        #if UNITY_STANDALONE || UNITY_EDITOR
            var folder = GameDataManager.GM.PlyrConfigData.ExportFolder;
            ExportSavePicker.Create(gameObject).Pick(ExportNames.DefaultName(chars.Select(c => c.Short).ToList()) + ".mp4", folder, StartExport);
        #else
            ShowResult("Export", "Export is only available on computers.", false);
        #endif
    }

    private void StartExport(string chosenPath)
    {
        var byPath = probed.ToDictionary(c => c.Path, c => c, StringComparer.Ordinal);
        var jobs = new List<ExportJob>();
        if(separate && chars.Count > 1)
        {
            foreach(var c in chars)
            {
                var clips = c.Clips.Where(byPath.ContainsKey).Select(p => byPath[p]).ToList();
                if(clips.Count == 0) { continue; }
                jobs.Add(new ExportJob { Label = c.Short, Clips = clips, OutputPath = ExportNames.Unique(ExportNames.SeparatePath(chosenPath, c.Short), File.Exists) });
            }
        }
        else
        {
            var clips = chars.SelectMany(c => c.Clips).Where(byPath.ContainsKey).Select(p => byPath[p]).ToList();
            jobs.Add(new ExportJob { Clips = clips, OutputPath = chosenPath });
        }
        if(jobs.Count == 0) { ShowResult("Export failed", "None of the clips could be read.", false); return; }

        SaveChoices(Path.GetDirectoryName(chosenPath));
        var settings = new ExportSettings
        {
            ClipVolume = clipSlider.value, MusicVolume = music.Count > 0 ? musicSlider.value : 0, MusicPaths = music.ToList(),
            VideoCodec = codec, AudioCodec = audioCodec, Gpu = gpu, TargetHeight = targetHeight
        };

        mode = Mode.Working;
        mixer.SetActive(false); options.SetActive(false); resultRow.SetActive(false);
        bar.SetActive(true);
        ShowProgress(0f);
        title.text = "Exporting...";
        Bind(buttonB, labelB, "Cancel", CancelExport, true);
        buttonA.gameObject.SetActive(false); buttonC.gameObject.SetActive(false);
        Place(0f, 0f, 0f);

        runner = new ExportRunner();
        cts = new CancellationTokenSource();
        lastOutput = jobs[0].OutputPath;
        lastWasSeparate = jobs.Count > 1;
        var r = runner;
        var token = cts.Token;
        Task.Run(() => r.RunAsync(jobs, settings, token));
    }

    private void CancelExport()
    {
        cts?.Cancel();
        body.text = "Cancelling...";
    }

    private void Update()
    {
        if(!IsOpen) { return; }
        if(mode == Mode.Setup && probed != null && (buttonA.interactable != (probed.Count > 0 && toolError == null))) { RefreshOptions(); }
        if(mode == Mode.Setup && probed != null && sizeButton.GetComponentInChildren<Text>().text.EndsWith("clips...")) { RefreshOptions(); }
        if(mode != Mode.Working || runner == null) { return; }

        ShowProgress(runner.Fraction);
        var elapsed = (DateTime.UtcNow - runner.StartedUtc).TotalSeconds;
        var remaining = runner.Fraction > 0.03f ? ExportNames.FormatRemaining(elapsed * (1 - runner.Fraction) / runner.Fraction) : string.Empty;
        body.text = runner.Stage + "   " + Mathf.RoundToInt(runner.Fraction * 100f) + "%" + (remaining.Length > 0 ? "   -   " + remaining : string.Empty) +
            "\nSaving to " + (lastWasSeparate ? Path.GetDirectoryName(lastOutput) : Path.GetFileName(lastOutput)) + "\nThe export keeps going if you close this window.";
        if(!runner.Done) { return; }

        var done = runner;
        runner = null;
        if(done.Cancelled) { ShowResult("Export cancelled", "Nothing was saved.", false); }
        else if(done.Error != null) { ShowResult("Export failed", done.Error, false); }
        else { ShowResult("Export finished", (done.Outputs.Count > 1 ? done.Outputs.Count + " videos saved in:\n" + Path.GetDirectoryName(done.Outputs[0]) : "Saved:\n" + done.Outputs[0]), true); }
    }

    private void ShowResult(string heading, string text, bool success)
    {
        mode = Mode.Result;
        mixer.SetActive(false); options.SetActive(false); resultRow.SetActive(false); bar.SetActive(false); orderView.SetActive(false);
        title.text = heading;
        body.text = text;
        if(success)
        {
            Bind(buttonA, labelA, ExportRunner.Os == DesktopOs.Mac ? "Show in Finder" : ExportRunner.Os == DesktopOs.Windows ? "Show in Explorer" : "Show folder", () => ExportShell.Reveal(lastOutput), false);
            Bind(buttonC, labelC, lastWasSeparate ? "Open folder" : "Play", () => OpenResult(), false);
            Bind(buttonB, labelB, "Close", Close, false);
            Place(-330f, 330f, 0f);
            //Show in Finder, Close, and Play sit in a row; Play in the middle
            var rtC = (RectTransform)buttonC.transform; rtC.anchoredPosition = new Vector2(0f, 30f);
        }
        else
        {
            buttonA.gameObject.SetActive(false); buttonC.gameObject.SetActive(false);
            Bind(buttonB, labelB, "Close", Close, false);
            Place(0f, 0f, 0f);
        }
    }

    private void OpenResult()
    {
        if(lastWasSeparate) { ExportShell.Reveal(Path.GetDirectoryName(lastOutput)); return; }
        ExportShell.Open(lastOutput);
    }

    private void Close()
    {
        //Closing while it encodes only hides the window; Cancel stops it
        root.SetActive(false);
    }
}
