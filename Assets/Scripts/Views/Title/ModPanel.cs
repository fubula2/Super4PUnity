using System.IO;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;

//Panel that lists all Mods in Mod Folder
public class ModPanel : MonoBehaviour
{
    public SourcePanel SourcePanel;
    public GameObject ContentList;
    public GameObject ModPreviewPanel;
    public ObjectPooler ItemPooler;
    public Text ModLabelTxt;
    public Text NoModsMsg;
    public InputField SearchInput;
    //public Text ModCountTxt;
    private int ModCount;
    public bool IsSearching => SearchInput != null && SearchInput.isFocused;
    private List<ModListItem> ContentListItems;
    private float InitialContentListHeight;
    private float InitialContentListOffsetMinY;
    
    void Start() {
        ContentListItems = new List<ModListItem>();
    }

    public void Initialize() 
    {
        ModCount = 0;

        var contentListRect = ContentList.GetComponent<RectTransform>();
        InitialContentListHeight = contentListRect.rect.height;
        InitialContentListOffsetMinY = contentListRect.offsetMin.y;

        SpriteLibrary.Unreadable.Clear();   //refilled below by any icon the system will not let the app read
        var index = BuildItems();

        if(index == 0) {
            NoModsMsg.text = NoModsMsg.text + GameDataManager.GM.GetModsPath().CleanFolderPath();
            NoModsMsg.gameObject.SetActive(true);
        }

        ResizeContentList(index);

        SearchInput.SetTextWithoutNotify(string.Empty);
        SearchInput.onValueChanged.RemoveListener(FilterMods);
        SearchInput.onValueChanged.AddListener(FilterMods);
    }

    //Creates a list item for every mod folder; returns how many
    private int BuildItems()
    {
        var charDirs = GameDataManager.GM.CharDirs;
        var index = 0;

        foreach(var charDir in charDirs)
        {
            //TODO: Should we display long name or short name?
            
            var modPath = Path.GetFileName(charDir.TrimEnd('/', '\\')).Substring("CHAR_".Length);

            var modShortName = modPath.Substring(modPath.LastIndexOf('_') + 1);

            SpriteLibrary.SL.AddExternalSprite(MediaFiles.IconIn(charDir, modShortName), modShortName);

            var modListItem = ItemPooler.GetPooledObject("ModListItem", ContentList.transform).GetComponent<ModListItem>();
            modListItem.ModName = modShortName;
            modListItem.ModPath = modPath;
            modListItem.Label.text = modPath + (MediaFiles.VideosIn(charDir).Count == 0 ? "  (no videos)" : string.Empty);
            modListItem.ShowAs(ShowIcons);
            Place(modListItem, index);
            modListItem.Toggle.isOn = false;
            modListItem.ModPreviewPanel = ModPreviewPanel;

            modListItem.Toggle.onValueChanged.AddListener(delegate { 
                OnItemSelect(modListItem); });
            ContentListItems.Add(modListItem);

            index++;
        }
        return index;
    }

    //Re-reads the mod list in place after a download: new mods appear, ticked mods stay ticked, the search text stays
    public void RefreshList()
    {
        if(ContentListItems == null) { return; }
        var ticked = new HashSet<string>(ContentListItems.Where(i => i.Toggle.isOn).Select(i => i.ModPath));
        foreach(var item in ContentListItems)
        {
            item.Toggle.onValueChanged.RemoveAllListeners();
            item.Toggle.SetIsOnWithoutNotify(false);
            ItemPooler.RepoolObject(item.gameObject);
        }
        ContentListItems.Clear();

        BuildItems();
        ModCount = 0;
        foreach(var item in ContentListItems)
        {
            if(!ticked.Contains(item.ModPath)) { continue; }
            item.Toggle.SetIsOnWithoutNotify(true);
            ModCount++;
        }
        ModLabelTxt.text = "Chars - " + ModCount;
        NoModsMsg.gameObject.SetActive(ContentListItems.Count == 0);
        FilterMods(SearchInput.text);
    }

    //Names are one row each; icons are a grid of tiles
    private static bool ShowIcons => GameDataManager.GM.PlyrConfigData.CharListIcons;
    private const float RowHeight = 45f;
    private const float IconAreaWidth = 680f;
    private static float IconStep => ModListItem.TileSize + 3f;
    private static int IconColumns => Mathf.Max(1, Mathf.FloorToInt(IconAreaWidth / IconStep));

    private static void Place(ModListItem item, int slot)
    {
        item.transform.localPosition = ShowIcons
            ? new Vector3(slot % IconColumns * IconStep, -(slot / IconColumns) * IconStep, 0)
            : new Vector3(0, -RowHeight * slot, 0);
    }

    //The settings window switched between icons and names
    public void ApplyListStyle()
    {
        if(ContentListItems == null) { return; }
        foreach(var item in ContentListItems) { item.ShowAs(ShowIcons); }
        FilterMods(SearchInput.text);
    }

    //--Resizing the icons with the pointer or fingers over the list--
    private ScrollRect listScroll;
    private float scrollSensitivity;
    private CanvasGroup listGroup;
    private float nextWheelStep;
    private float pinchDistance;
    private bool pinching;

    private void StepIconSize(int step)
    {
        var size = Mathf.Clamp(ModListItem.SizeIndex + step, 0, ModListItem.SizeNames.Length - 1);
        if(size == ModListItem.SizeIndex) { return; }
        GameDataManager.GM.PlyrConfigData.CharIconSize = size;
        GameDataManager.GM.SavePlyrCfgData();
        ApplyListStyle();
    }

    //On top at this point of the screen, so nothing happens behind a pop-up or the settings window
    private bool IsOverList(Vector2 position)
    {
        var events = UnityEngine.EventSystems.EventSystem.current;
        if(events == null || listScroll == null) { return false; }
        var hits = new List<UnityEngine.EventSystems.RaycastResult>();
        events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = position }, hits);
        return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(listScroll.transform);
    }

    private void Update()
    {
        if(ContentListItems == null || !GameDataManager.IsPlayerDataLoaded) { return; }
        if(listScroll == null)
        {
            listScroll = ContentList.GetComponentInParent<ScrollRect>();
            if(listScroll == null) { return; }
            scrollSensitivity = listScroll.scrollSensitivity;
        }
        if(UpdatePinch()) { return; }
        UpdateZoomKeys();
    }

    //Computers, as in a web browser: Ctrl (Cmd on a Mac) with the scroll wheel, + or -, and 0 for the default size
    private void UpdateZoomKeys()
    {
        var keys = UnityEngine.InputSystem.Keyboard.current;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        var held = keys != null && (keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed || keys.leftCommandKey.isPressed || keys.rightCommandKey.isPressed);
        var zooming = held && ShowIcons && mouse != null && IsOverList(mouse.position.ReadValue());
        listScroll.scrollSensitivity = zooming ? 0f : scrollSensitivity;   //the wheel must not also move the list
        if(!zooming) { return; }

        var wheel = mouse.scroll.ReadValue().y;
        if(Mathf.Abs(wheel) > 0.01f && Time.unscaledTime >= nextWheelStep)
        {
            nextWheelStep = Time.unscaledTime + 0.25f;   //one step per flick: trackpads send a stream of small scrolls
            StepIconSize(wheel > 0 ? 1 : -1);
        }
        if(keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame) { StepIconSize(1); }
        if(keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame) { StepIconSize(-1); }
        if(keys.digit0Key.wasPressedThisFrame) { StepIconSize(-ModListItem.SizeNames.Length); }
    }

    //Touch screens: pinch two fingers apart or together on the list
    private bool UpdatePinch()
    {
        var touch = UnityEngine.InputSystem.Touchscreen.current;
        if(touch == null) { return false; }
        var down = touch.touches.Where(t => t.press.isPressed).Take(2).ToList();
        if(down.Count < 2)
        {
            //The list stays locked until every finger is off, and one frame more, so lifting them does not tick a character
            if(pinching && down.Count == 0) { StartCoroutine(EndPinch()); pinching = false; }
            return pinching;
        }

        var a = down[0].position.ReadValue();
        var b = down[1].position.ReadValue();
        var distance = Vector2.Distance(a, b);
        if(!pinching)
        {
            if(!ShowIcons || !IsOverList(a) || !IsOverList(b)) { return false; }
            pinching = true;
            pinchDistance = distance;
            if(listGroup == null) { listGroup = ContentList.GetComponent<CanvasGroup>(); }
            if(listGroup == null) { listGroup = ContentList.AddComponent<CanvasGroup>(); }
            listGroup.interactable = false;
            listScroll.enabled = false;
        }
        else if(distance > pinchDistance * 1.25f) { pinchDistance = distance; StepIconSize(1); }
        else if(distance < pinchDistance * 0.8f) { pinchDistance = distance; StepIconSize(-1); }
        return true;
    }

    private System.Collections.IEnumerator EndPinch()
    {
        yield return null;
        listGroup.interactable = true;
        listScroll.enabled = true;
    }

    private void ResizeContentList(int visibleCount)
    {
        var contentListRect = ContentList.GetComponent<RectTransform>();
        var listHeight = ShowIcons ? (visibleCount + IconColumns - 1) / IconColumns * IconStep : visibleCount * RowHeight;
        var heightDiff = Mathf.Max(0f, listHeight - InitialContentListHeight);
        contentListRect.offsetMin = new Vector2(contentListRect.offsetMin.x, InitialContentListOffsetMinY - heightDiff);
    }

    //Show only mods matching the search text; ticked mods stay ticked while hidden
    public void FilterMods(string searchText)
    {
        var visibleCount = 0;
        foreach(var item in ContentListItems)
        {
            var isMatch = ModFilter.Matches(item.ModPath, searchText);
            item.gameObject.SetActive(isMatch);
            if(isMatch)
            {
                Place(item, visibleCount);
                visibleCount++;
            }
        }
        ResizeContentList(visibleCount);
    }

    private void ClearSearch()
    {
        if(string.IsNullOrEmpty(SearchInput.text)) { return; }
        SearchInput.SetTextWithoutNotify(string.Empty);
        FilterMods(string.Empty);
    }

    public void OnItemSelect(ModListItem modListItem, bool isFromPreset = false)
    {
        ModCount += modListItem.Toggle.isOn ? 1 : -1;
        ModLabelTxt.text = "Chars - " + ModCount;
        //ModCountTxt.text = ModCount + " selected";

        if(!isFromPreset) { SourcePanel.OnModToggle(modListItem.Toggle.isOn, modListItem.ModPath, true); }
        SourcePanel.CheckPlayBtn();
    }

    public void OnSelectAll()
    {
        foreach(var item in ContentListItems)
        {
            if(item.gameObject.activeSelf && !item.Toggle.isOn) { item.Toggle.isOn = true; }
        }
    }

    public void OnClear(bool isFromPreset = false)
    {
        foreach(var item in ContentListItems)
        {
            if(!isFromPreset && !item.gameObject.activeSelf) { continue; }
            if(item.Toggle.isOn) { 
                if(isFromPreset) { 
                    item.Toggle.SetIsOnWithoutNotify(false);
                    OnItemSelect(item, isFromPreset);
                }
                else { item.Toggle.isOn = false; }
            }
        }
    }

    //Invoked by SourcePanel when changing source
    //True = All mods found. False = Some mods not found
    public bool SetModsByString(string modListStr)
    {
        ClearSearch();
        OnClear(true);
        var allModsFound = true;

        foreach(var modPath in modListStr.Split(','))
        {
            //TODO: If don't find a matching mod, put up a warning message
            var item = ContentListItems.FirstOrDefault(x => x.ModPath == modPath.Trim());
            if(item != null)
            {
                item.Toggle.SetIsOnWithoutNotify(true);
                OnItemSelect(item, true);
            }
            //Remove "broken" reference
            else
            { 
                if(allModsFound) { 
                    allModsFound = false; 
                }
                SourcePanel.OnModToggle(false, modPath, true);
            }
        }

        return allModsFound;
    }

    //Call before leaving scene to clear unused mod sprites
    public void RemoveUnusedSprites()
    {
        SpriteLibrary.SL.RemoveSpritesByName(ContentListItems.Where(x => !x.Toggle.isOn).Select(x => x.ModName));
    }
}