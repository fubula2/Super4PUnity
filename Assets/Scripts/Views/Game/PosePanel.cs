using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.UI;

public class PosePanel : MonoBehaviour
{
    public GameObject MainPanel;
    public GameObject ListPanel;
    public Scrollbar VerticalScrollbar;
    public ObjectPooler PoseItemPooler;
    public Button HelpBtn;

    public Image PlaybackStyleBtnImg;
    public Text PlaybackStyleBtnTxt;
    public PlaybackStyle PlaybackStyle;
    public Color DefaultTxtColor;
    private Color LockedTxtColor;
    public Color DefaultBtnColor;
    private Color LockedBtnColor;
    public Color SelectedBtnColor;

    private List<PoseListItem> ContentListItems;
    private PoseListItem ActiveItem; 
    private PoseListItem NextItem;
    private PoseListItem SelectedItem;

    private string DefaultBlockSpriteName;
    private string NextBlockSpriteName;

    private float ItemHeight;
    private float fittedTop = -1f, fittedHeight = -1f;
    private bool IsVisible;
    private readonly int PANEL_WIDTH = 260;

    public void Initialize()
    {
        IsVisible = true;
        ContentListItems = new List<PoseListItem>();
        DefaultBlockSpriteName = "WhiteButton";
        NextBlockSpriteName = "YellowSelectedButton";
        SetPlaybackStyle(GameDataManager.GM.PlyrConfigData.PosePlaybackStyle);

        LockedTxtColor = new Color(77, 77, 77);
        LockedBtnColor = new Color(191, 191, 191);
        
        HelpBtn.onClick.AddListener(VideoController.VC.OnHelpClick);
    }
    
    public void CreatePoses(int poseCount)
    {
        //Remove extra pose btns if any
        if(ContentListItems.Count > poseCount) 
        {
            for(var i = poseCount; i < ContentListItems.Count; i++)
            {
                var item = ContentListItems[i];
                item.BlockBtn.onClick.RemoveAllListeners();
                PoseItemPooler.RepoolObject(item.gameObject);
            }
            ContentListItems.RemoveRange(poseCount, ContentListItems.Count - poseCount);
            
        }
        for(var i = ContentListItems.Count; i < poseCount; i++)
        {
            var poseItem = PoseItemPooler.GetPooledObject("PoseBtn_" + i.ToString(), ListPanel.transform).GetComponent<PoseListItem>();
            var poseIndex = i;

            if(ItemHeight == 0) { ItemHeight = poseItem.RectTrans.rect.height; }

            poseItem.RectTrans.anchoredPosition = new Vector3(0, i * -ItemHeight, 0);
            poseItem.BlockImg.sprite = SpriteLibrary.SL.GetSpriteByName(DefaultBlockSpriteName);
            poseItem.NumText.text = (i+1).ToString();
            poseItem.BlockBtn.onClick.AddListener(() => OnSelectItem(poseIndex, true));

            //Hold the button, or right-click it (two-finger click on a trackpad), to switch the pose off or on
            poseItem.BlockBtn.onRightClick.RemoveAllListeners();
            poseItem.BlockBtn.onRightClick.AddListener(() => TogglePoseDisabled(poseIndex));
            poseItem.BlockBtn.onLongPress.RemoveAllListeners();
            poseItem.BlockBtn.onLongPress.AddListener(() => TogglePoseDisabled(poseIndex));
            poseItem.BlockBtn.EnableLongPress = true;
            
            ContentListItems.Add(poseItem);
        }
        ResizeScrollView(ContentListItems.Count);
        ApplyDisabledLook();
    }

    //--Poses the player switched off--
    private static readonly Color DisabledBtnColor = new Color(1f, 1f, 1f, 0.35f);
    private static readonly Color DisabledTxtColor = new Color(0.85f, 0.25f, 0.25f, 0.8f);

    private List<string> ListedClips => VideoController.VC.CharacterPanel.ListedVideoPaths;

    public void TogglePoseDisabled(int index)
    {
        var clips = ListedClips;
        if(index < 0 || index >= clips.Count) { return; }
        var keys = GameDataManager.GM.PlyrConfigData.DisabledPoseKeys;
        var path = clips[index];

        if(!DisabledPoses.IsDisabled(keys, path) && !DisabledPoses.CanDisable(clips, keys, path))
        {
            VideoController.VC.ShowNotice("At least one pose has to stay on.");
            return;
        }
        var off = DisabledPoses.Toggle(keys, path);
        GameDataManager.GM.SavePlyrCfgData();
        VideoController.VC.ShowNotice(off ? "Pose " + (index + 1) + " is skipped now. Hold it or right-click it to turn it back on." : "Pose " + (index + 1) + " is back on.");

        if(!off) { ResetLook(ContentListItems[index]); }
        ApplyDisabledLook();
        VideoController.VC.OnPoseEnabledChanged();
    }

    private void ResetLook(PoseListItem item)
    {
        if(item == ActiveItem) { return; }
        if(item == NextItem) { item.BlockImg.color = Color.white; item.NumText.color = Color.white; }
        else { item.BlockImg.color = DefaultBtnColor; item.NumText.color = DefaultTxtColor; }
    }

    //Switched-off poses are dimmed with a red number (the pose that is playing right now keeps its normal look)
    public void ApplyDisabledLook()
    {
        if(ContentListItems == null || VideoController.VC == null || VideoController.VC.CharacterPanel == null) { return; }
        var clips = ListedClips;
        var keys = GameDataManager.GM.PlyrConfigData.DisabledPoseKeys;
        for(var i = 0; i < ContentListItems.Count; i++)
        {
            var item = ContentListItems[i];
            var off = i < clips.Count && DisabledPoses.IsDisabled(keys, clips[i]);
            if(off && item != ActiveItem) { item.BlockImg.color = DisabledBtnColor; item.NumText.color = DisabledTxtColor; }
            else if(!off && item.NumText.color == DisabledTxtColor) { ResetLook(item); }
        }
    }



    public void OnSelectItem(int index, bool isManual)
    {
        var item = ContentListItems[index];
        if(item == SelectedItem || item == ActiveItem) { return; }

        //Set previously selected to normal style
        if(SelectedItem != null && SelectedItem != ActiveItem) { 
            SelectedItem.BlockBtn.image.sprite = SpriteLibrary.SL.GetSpriteByName(DefaultBlockSpriteName);
            SelectedItem.BlockBtn.image.color = DefaultBtnColor;
        }

        //Set new SelectedItem & style
        SelectedItem = item;

        //Make btn lighter if clicked
        if(isManual) {
            SelectedItem.BlockBtn.image.color = SelectedBtnColor;
        } else {
            SelectedItem.NumText.color = Color.white;
        }
        VideoController.VC.OnPoseSelected(index);

        Debug.Log("Selected set: " + index);
    }

    public void StyleBtns(bool hasActiveItem, bool hasNextItem)
    {
        if(hasActiveItem)
        {
            SetActivePose(VideoController.VC.ActivePoseIndex);
        }
        else if(ActiveItem != null)
        {
            ActiveItem.BlockBtn.interactable = true;
            ActiveItem.BlockImg.color = DefaultBtnColor;
            ActiveItem.NumText.color = DefaultTxtColor;
            ActiveItem = null;
        }

        if(hasNextItem)
        {
            SetNextPose(VideoController.VC.NextPoseIndex);
        }
        else if(NextItem != null)
        {
            NextItem.BlockImg.sprite = SpriteLibrary.SL.GetSpriteByName(DefaultBlockSpriteName);
            NextItem.BlockImg.color = DefaultBtnColor;

            if(NextItem != ActiveItem) { 
                NextItem.NumText.color = DefaultTxtColor; 
            }
           
            NextItem = null;
        }

        ApplyDisabledLook();
    }

    //Strictly styling of button
    public void SetActivePose(int index)
    {
        if(index >= ContentListItems.Count) { return; }
        
        var item = ContentListItems[index];
        if(item == ActiveItem) { return; }

        if(SelectedItem != null) {
            SelectedItem = null;
        }
        if(ActiveItem != null) {
            ActiveItem.BlockBtn.interactable = true;
            ActiveItem.BlockImg.color = DefaultBtnColor;
            ActiveItem.NumText.color = DefaultTxtColor;
        }

        ActiveItem = item;
        ActiveItem.BlockBtn.interactable = false;
        ActiveItem.BlockImg.sprite = SpriteLibrary.SL.GetSpriteByName(DefaultBlockSpriteName);
        ActiveItem.BlockImg.color = Color.white;
        ActiveItem.NumText.color = Color.white;

        ApplyDisabledLook();
    }
    public void SetNextPose(int index)
    {
        if(index >= ContentListItems.Count) { return; }

        var item = ContentListItems[index];
        if(item == NextItem) { return; }

        if(NextItem != null && NextItem != ActiveItem) {
            NextItem.BlockImg.sprite = SpriteLibrary.SL.GetSpriteByName(DefaultBlockSpriteName);
            NextItem.BlockImg.color = DefaultBtnColor;
            NextItem.NumText.color = DefaultTxtColor;
        }

        NextItem = item;
        NextItem.NumText.color = Color.white;

        if(NextItem != ActiveItem) {
            NextItem.BlockImg.sprite = SpriteLibrary.SL.GetSpriteByName(NextBlockSpriteName);
            NextItem.BlockImg.color = Color.white;
            
        }

        ApplyDisabledLook();
    }

    public void TogglePlaybackStyle()
    {
        SetPlaybackStyle(PlaybackStyleInfo.Next(PlaybackStyle));
        VideoController.VC.OnTogglePoseStyle();
        
        if(SelectedItem != null) { 
            SelectedItem.BlockBtn.image.color = DefaultBtnColor;
        }
    }

    public void SetPlaybackStyle(PlaybackStyle style)
    {
        switch(style)
        {
            case(PlaybackStyle.Loop):
                PlaybackStyleBtnTxt.color = DefaultTxtColor;
                PlaybackStyleBtnTxt.rectTransform.offsetMax = new Vector2(PlaybackStyleBtnTxt.rectTransform.offsetMax.x, -60);
                break;

            default:
                if(PlaybackStyle == PlaybackStyle.Loop)
                {
                    PlaybackStyleBtnTxt.color = Color.white;
                    PlaybackStyleBtnTxt.rectTransform.offsetMax = new Vector2(PlaybackStyleBtnTxt.rectTransform.offsetMax.x, 0);
                }
                break;    
        }
        PlaybackStyle = style;
        PlaybackStyleBtnTxt.text = PlaybackStyleInfo.Label(style);
        PlaybackStyleBtnTxt.resizeTextForBestFit = true; PlaybackStyleBtnTxt.resizeTextMinSize = 10; PlaybackStyleBtnTxt.resizeTextMaxSize = Mathf.Max(PlaybackStyleBtnTxt.fontSize, 10);
        PlaybackStyleBtnImg.sprite = SpriteLibrary.SL.GetSpriteByName(PlaybackStyleInfo.SpriteName(style));
        PlaybackStyleBtnImg.color = PlaybackStyleInfo.Tint(style);
    }

    private void ResizeScrollView(int listCount)
    {
        VerticalScrollbar.value = 1;
        DrawerFit.SizeContent(ListPanel.GetComponent<RectTransform>(), ItemHeight * listCount, MainPanel.GetComponent<RectTransform>().rect.height);
    }

    //Keeps the list within the video picture and above the sound bar
    public void FitTo(float pictureHeight, float barTop)
    {
        var drawer = MainPanel.GetComponent<RectTransform>();
        var (top, height) = DrawerFit.For(drawer, pictureHeight, barTop);
        if(Mathf.Abs(top - fittedTop) < 0.5f && Mathf.Abs(height - fittedHeight) < 0.5f) { return; }
        fittedTop = top; fittedHeight = height;
        DrawerFit.Place(drawer, top, height);
        ResizeScrollView(ContentListItems.Count);
    }

    public void SetVisible(bool visible) { if(IsVisible != visible) { TogglePosePanel(); } }

    public void TogglePosePanel()
    {
        var rect = MainPanel.GetComponent<RectTransform>();
        if (IsVisible)
        {
            rect.offsetMin = new Vector2(rect.offsetMin.x + PANEL_WIDTH, rect.offsetMin.y);
            rect.offsetMax = new Vector2(rect.offsetMax.x + PANEL_WIDTH, rect.offsetMax.y);
            HelpBtn.gameObject.SetActive(false);
        } 
        else
        {
            rect.offsetMin = new Vector2(rect.offsetMin.x - PANEL_WIDTH, rect.offsetMin.y);
            rect.offsetMax = new Vector2(rect.offsetMax.x - PANEL_WIDTH, rect.offsetMax.y);
            HelpBtn.gameObject.SetActive(true);
        }
        IsVisible = !IsVisible;
    }
}