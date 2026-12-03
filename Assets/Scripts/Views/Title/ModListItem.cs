using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ModListItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public string ModName;
    public string ModPath;
    public Toggle Toggle;
    public Text Label;
    public GameObject ModPreviewPanel;

    //Icon tiles come in three sizes: default, larger, largest
    public static readonly string[] SizeNames = { "Default", "Larger", "Largest" };
    private static readonly float[] TileSizes = { 110f, 160f, 215f };
    private static readonly float[] BoxScales = { 1f, 1.25f, 1.5f };
    public static int SizeIndex => Mathf.Clamp(GameDataManager.GM.PlyrConfigData.CharIconSize, 0, TileSizes.Length - 1);
    public static float TileSize => TileSizes[SizeIndex];
    private bool showingIcons;

    private Image icon;
    private bool captured;
    private Vector2 itemSize, toggleSize, boxMin, boxMax, boxPos;

    //Names: the usual row (tick box and name). Icons: a square tile showing the character's picture, tick box in its corner;
    //a mod without a picture keeps its name on the tile.
    public void ShowAs(bool icons)
    {
        showingIcons = icons;
        if(icons && ModPreviewPanel != null) { ModPreviewPanel.SetActive(false); }
        var item = (RectTransform)transform;
        var toggle = (RectTransform)Toggle.transform;
        var box = (RectTransform)Toggle.transform.Find("Background");
        if(!captured)
        {
            captured = true;
            itemSize = item.sizeDelta; toggleSize = toggle.sizeDelta;
            boxMin = box.anchorMin; boxMax = box.anchorMax; boxPos = box.anchoredPosition;
        }

        var sprite = icons ? SpriteLibrary.SL.GetSpriteByName(ModName) : null;
        item.sizeDelta = icons ? new Vector2(TileSize, TileSize) : itemSize;
        toggle.sizeDelta = icons ? new Vector2(TileSize, TileSize) : toggleSize;
        box.anchorMin = icons ? Vector2.up : boxMin;
        box.anchorMax = icons ? Vector2.up : boxMax;
        var boxScale = icons ? BoxScales[SizeIndex] : 1f;
        box.localScale = new Vector3(boxScale, boxScale, 1f);
        box.anchoredPosition = icons ? new Vector2(20f, -20f) * boxScale : boxPos;
        Label.enabled = sprite == null;

        if(sprite != null && icon == null)
        {
            var go = new GameObject("Icon", typeof(RectTransform));
            go.transform.SetParent(toggle, false);
            go.transform.SetAsFirstSibling();   //under the tick box
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(4f, 4f); rt.offsetMax = new Vector2(-4f, -4f);
            icon = go.AddComponent<Image>();   //takes clicks, so pressing the picture ticks the character
            icon.preserveAspect = true;
        }
        if(icon != null)
        {
            icon.sprite = sprite;
            icon.gameObject.SetActive(sprite != null);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if(showingIcons) { return; }   //the picture is already in the list
        var modImg = ModPreviewPanel.transform.GetChild(0).GetComponent<Image>();
        modImg.sprite = SpriteLibrary.SL.GetSpriteByName(ModName);
        ModPreviewPanel.SetActive(true);
    }
 
    public void OnPointerExit(PointerEventData eventData)
    {    
        ModPreviewPanel.SetActive(false);
    }
}