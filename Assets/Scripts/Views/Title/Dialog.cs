using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

//Reusable modal: title, body text, up to two buttons, a list of choices, or a checklist
public class Dialog : MonoBehaviour
{
    public GameObject Root;
    public Text TitleText;
    public Text BodyText;
    public Button ButtonA;
    public Button ButtonB;
    public Text LabelA;
    public Text LabelB;
    public GameObject ListScroll;
    public RectTransform ListContent;
    public Button ItemTemplate;

    //Checklist mode
    public Toggle ToggleTemplate;
    public Button ButtonAll;
    public Button ButtonNone;

    private readonly List<GameObject> items = new List<GameObject>();
    private readonly List<Toggle> toggles = new List<Toggle>();
    private static readonly Color CancelRed = new Color(0.85f, 0.12f, 0.12f, 1f);
    private Color defaultCancelColor;
    private Color defaultCancelLabelColor;
    private bool capturedCancel;
    private Func<IReadOnlyList<int>, string> confirmLabelFor;
    private string baseConfirmLabel;
    //Checkbox-only dialogs: which boxes were ticked when OK or the cancel button was pressed
    public IReadOnlyList<int> LastTicked { get; private set; } = new List<int>();
    private bool optionalChecks;   //checkbox-only dialog: confirm works with nothing ticked, and All/None are hidden

    public bool IsOpen => Root.activeSelf;

    public void Show(string title, string body, string labelA, Action onA, string labelB = null, Action onB = null)
    {
        Prepare(title, body, false);
        SizeBox(false);
        ListScroll.SetActive(false);
        Bind(ButtonA, LabelA, labelA, onA);
        Bind(ButtonB, LabelB, labelB, onB);
        CenterButtons();
        Root.SetActive(true);
    }

    //onPick receives the chosen index; the cancel button is ButtonB
    public void ShowList(string title, string body, IReadOnlyList<string> labels, Action<int> onPick, string cancelLabel, Action onCancel)
    {
        Prepare(title, body, true);
        SizeBox(false);
        Bind(ButtonA, LabelA, null, null);
        Bind(ButtonB, LabelB, cancelLabel, onCancel);
        CenterButtons();
        ListScroll.SetActive(true);

        const float itemHeight = 60f;
        for(var i = 0; i < labels.Count; i++)
        {
            var index = i;
            var item = Instantiate(ItemTemplate, ListContent);
            item.gameObject.SetActive(true);
            var rt = (RectTransform)item.transform;
            rt.anchoredPosition = new Vector2(0, -i * (itemHeight + 8));
            Fit(item.GetComponentInChildren<Text>(), labels[i], 10, 14);
            item.onClick.AddListener(() => { Hide(); onPick(index); });
            items.Add(item.gameObject);
        }
        ListContent.sizeDelta = new Vector2(ListContent.sizeDelta.x, labels.Count * (itemHeight + 8));
        ScrollToTop();
        Root.SetActive(true);
    }

    private const float ChecklistRowHeight = 52f;
    private const float IconTile = 130f;
    private Button viewButton;
    private readonly List<Sprite> pickSprites = new List<Sprite>();
    private Image hoverPreview;

    //For a checklist of characters: a button that switches between names and icons. In names, pointing at a row shows its icon.
    //paths lines up with the rows; null where a character has no picture.
    public void OfferIcons(IReadOnlyList<string> paths)
    {
        if(paths == null || paths.Count != toggles.Count || paths.All(p => p == null)) { return; }
        foreach(var path in paths) { pickSprites.Add(LoadSprite(path)); }

        if(viewButton == null)
        {
            viewButton = Instantiate(ButtonAll, ButtonAll.transform.parent);
            viewButton.name = "ViewBtn";
            var vrt = (RectTransform)viewButton.transform;
            var all = (RectTransform)ButtonAll.transform;
            var none = (RectTransform)ButtonNone.transform;
            const float extra = 40f;   //"Names" needs more room than "All" between the button's rivets
            vrt.sizeDelta = new Vector2(all.sizeDelta.x + extra, all.sizeDelta.y);
            vrt.anchoredPosition = new Vector2(all.anchoredPosition.x - (none.anchoredPosition.x - all.anchoredPosition.x), all.anchoredPosition.y);
        }
        viewButton.gameObject.SetActive(true);
        viewButton.onClick = new Button.ButtonClickedEvent();
        viewButton.onClick.AddListener(() =>
        {
            GameDataManager.GM.PlyrConfigData.PickListIcons = !GameDataManager.GM.PlyrConfigData.PickListIcons;
            GameDataManager.GM.SavePlyrCfgData();
            LayoutChoicesView();
        });

        for(var i = 0; i < toggles.Count; i++)
        {
            var index = i;
            var hover = toggles[i].gameObject.AddComponent<HoverNotice>();
            hover.Entered = () => ShowPreview(GameDataManager.GM.PlyrConfigData.PickListIcons ? null : pickSprites[index], (RectTransform)toggles[index].transform);
            hover.Exited = () => ShowPreview(null, null);
        }
        LayoutChoicesView();
    }

    private static Sprite LoadSprite(string path)
    {
        if(path == null) { return null; }
        try
        {
            var texture = new Texture2D(2, 2);
            return texture.LoadImage(System.IO.File.ReadAllBytes(path)) ? Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f) : null;
        }
        catch(Exception e) when(e is System.IO.IOException || e is UnauthorizedAccessException) { return null; }
    }

    private void LayoutChoicesView()
    {
        var icons = GameDataManager.GM.PlyrConfigData.PickListIcons;
        viewButton.GetComponentInChildren<Text>().text = icons ? "Names" : "Icons";   //what pressing it shows
        ShowPreview(null, null);
        Canvas.ForceUpdateCanvases();
        var columns = Mathf.Max(1, Mathf.FloorToInt(ListContent.rect.width / IconTile));

        for(var i = 0; i < toggles.Count; i++)
        {
            var rt = (RectTransform)toggles[i].transform;
            var template = (RectTransform)ToggleTemplate.transform;
            var box = (RectTransform)rt.Find("Background");
            var templateBox = (RectTransform)template.Find("Background");
            var label = rt.Find("Label").GetComponent<Text>();
            var picture = rt.Find("Picture");
            var tile = icons && pickSprites[i] != null;

            if(icons)
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
                rt.sizeDelta = new Vector2(IconTile - 6f, IconTile - 6f);
                rt.anchoredPosition = new Vector2(i % columns * IconTile, -(i / columns) * IconTile);
                box.anchorMin = box.anchorMax = Vector2.up;
                box.anchoredPosition = new Vector2(20f, -20f);
            }
            else
            {
                rt.anchorMin = template.anchorMin; rt.anchorMax = template.anchorMax; rt.pivot = template.pivot;
                rt.sizeDelta = template.sizeDelta;
                rt.anchoredPosition = new Vector2(0, -i * ChecklistRowHeight);
                box.anchorMin = templateBox.anchorMin; box.anchorMax = templateBox.anchorMax;
                box.anchoredPosition = templateBox.anchoredPosition;
            }

            if(tile && picture == null)
            {
                var go = new GameObject("Picture", typeof(RectTransform));
                go.transform.SetParent(rt, false);
                go.transform.SetAsFirstSibling();   //under the tick box
                var prt = (RectTransform)go.transform;
                prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(6f, 6f); prt.offsetMax = new Vector2(-6f, -6f);
                var image = go.AddComponent<Image>();
                image.sprite = pickSprites[i]; image.preserveAspect = true;
                picture = go.transform;
            }
            if(picture != null) { picture.gameObject.SetActive(tile); }
            label.enabled = !tile;   //a character without a picture keeps its name on the tile
        }
        var height = icons ? (toggles.Count + columns - 1) / columns * IconTile : toggles.Count * ChecklistRowHeight;
        ListContent.sizeDelta = new Vector2(ListContent.sizeDelta.x, height);
        ScrollToTop();
    }

    //The hovered character's picture, at the right end of its row
    private void ShowPreview(Sprite sprite, RectTransform row)
    {
        if(sprite == null || row == null)
        {
            if(hoverPreview != null) { hoverPreview.gameObject.SetActive(false); }
            return;
        }
        var box = (RectTransform)Root.transform.Find("Box");
        if(hoverPreview == null)
        {
            var go = new GameObject("HoverPreview", typeof(RectTransform));
            go.transform.SetParent(box, false);
            hoverPreview = go.AddComponent<Image>();
            hoverPreview.preserveAspect = true;
            hoverPreview.raycastTarget = false;
            ((RectTransform)go.transform).sizeDelta = new Vector2(120f, 120f);
        }
        hoverPreview.sprite = sprite;
        hoverPreview.gameObject.SetActive(true);
        hoverPreview.transform.SetAsLastSibling();
        var y = box.InverseTransformPoint(row.TransformPoint(row.rect.center)).y;
        var half = box.rect.height / 2f - 90f;
        hoverPreview.transform.localPosition = new Vector3(box.rect.width / 2f - 75f, Mathf.Clamp(y, -half, half), 0f);
    }

    //A small box with two or three large cards side by side, each a choice with a line of detail under its name
    public void ShowChoices(string title, string body, IReadOnlyList<(string Name, string Detail)> choices, Action<int> onPick, string cancelLabel, Action onCancel)
    {
        Prepare(title, body, true);
        SizeBox(true);
        var box = (RectTransform)Root.transform.Find("Box");
        box.sizeDelta = new Vector2(SmallBox.x, ChoiceBoxHeight);   //room for the question above the cards
        ListScroll.SetActive(false);
        Bind(ButtonA, LabelA, null, null);
        Bind(ButtonB, LabelB, cancelLabel, onCancel);
        CenterButtons();

        const float gap = 24f;
        var width = (SmallBox.x - gap * (choices.Count + 1)) / choices.Count;
        for(var i = 0; i < choices.Count; i++)
        {
            var index = i;
            var card = new GameObject("Choice", typeof(RectTransform));
            card.transform.SetParent(box, false);
            var rt = (RectTransform)card.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 140f);
            rt.anchoredPosition = new Vector2((i - (choices.Count - 1) / 2f) * (width + gap), -24f);
            var image = card.AddComponent<Image>();
            image.color = CardYellow;
            var button = card.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => { Hide(); onPick(index); });
            CardText(rt, choices[i].Name, 34, 0.42f, 0.95f);
            CardText(rt, choices[i].Detail, 20, 0.08f, 0.42f);
            items.Add(card);
        }
        Root.SetActive(true);
    }

    private const float ChoiceBoxHeight = 430f;
    private static readonly Color CardYellow = new Color(1f, 0.8f, 0f, 1f);
    private static readonly Color CardBrown = new Color(0.34f, 0.25f, 0.03f, 1f);

    //Text filling the card between two heights (0 bottom, 1 top)
    private void CardText(RectTransform card, string value, int size, float from, float to)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(card, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, from); rt.anchorMax = new Vector2(1f, to);
        rt.offsetMin = new Vector2(12f, 0f); rt.offsetMax = new Vector2(-12f, 0f);
        var text = go.AddComponent<Text>();
        text.font = LabelB.font; text.color = CardBrown; text.alignment = TextAnchor.MiddleCenter;
        Fit(text, value, 10, size);
        text.raycastTarget = false;
    }

    //Confirm gets the ticked indexes and is disabled while none are ticked. Entries start ticked unless initiallyTicked is false.
    //confirmLabelFor (optional) renders the confirm button's text from the current selection.
    public void ShowChecklist(string title, string body, IReadOnlyList<string> labels, string confirmLabel, Action<IReadOnlyList<int>> onConfirm, string cancelLabel, Action onCancel,
        bool initiallyTicked = true, Func<IReadOnlyList<int>, string> confirmLabelFor = null, bool cancelIsRed = false, bool optionalChecks = false)
    {
        Prepare(title, body, true);
        this.optionalChecks = optionalChecks;
        SizeBox(optionalChecks);
        SetCancelRed(cancelIsRed);
        this.confirmLabelFor = confirmLabelFor;
        baseConfirmLabel = confirmLabel;
        ListScroll.SetActive(true);

        const float rowHeight = ChecklistRowHeight;
        for(var i = 0; i < labels.Count; i++)
        {
            var toggle = Instantiate(ToggleTemplate, ListContent);
            toggle.gameObject.SetActive(true);
            var rt = (RectTransform)toggle.transform;
            rt.anchoredPosition = new Vector2(0, -i * rowHeight);
            if(optionalChecks)
            {
                //A single checkbox with its text, centered in the (smaller) box
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(340f, rowHeight);
                rt.anchoredPosition = new Vector2(0f, -i * rowHeight);
            }
            Fit(toggle.GetComponentInChildren<Text>(), labels[i], 9, 18);
            toggle.SetIsOnWithoutNotify(initiallyTicked);
            toggle.onValueChanged.AddListener(_ => UpdateConfirm());
            toggles.Add(toggle);
            items.Add(toggle.gameObject);
        }
        ListContent.sizeDelta = new Vector2(ListContent.sizeDelta.x, labels.Count * rowHeight);
        ScrollToTop();

        BindRaw(ButtonA, LabelA, confirmLabel, () =>
        {
            var chosen = Selected();
            LastTicked = chosen;
            Hide();
            onConfirm(chosen);
        });
        LabelA.resizeTextForBestFit = true; LabelA.resizeTextMinSize = 10; LabelA.resizeTextMaxSize = 16;
        if(optionalChecks)
        {
            BindRaw(ButtonB, LabelB, cancelLabel, () => { LastTicked = Selected(); Hide(); onCancel?.Invoke(); });
        }
        else { Bind(ButtonB, LabelB, cancelLabel, onCancel); }
        CenterButtons();

        ButtonAll.gameObject.SetActive(!optionalChecks);
        ButtonNone.gameObject.SetActive(!optionalChecks);
        ButtonAll.onClick.RemoveAllListeners();
        ButtonNone.onClick.RemoveAllListeners();
        ButtonAll.onClick.AddListener(() => SetAll(true));
        ButtonNone.onClick.AddListener(() => SetAll(false));

        UpdateConfirm();
        Root.SetActive(true);
    }

    public void Hide()
    {
        Root.SetActive(false);
        Clear();
    }

    private void SetAll(bool on)
    {
        foreach(var t in toggles) { t.SetIsOnWithoutNotify(on); }
        UpdateConfirm();
    }

    //The cloned scroll view remembers its old position; a list must open at its first entry
    private void ScrollToTop()
    {
        ListContent.anchoredPosition = new Vector2(ListContent.anchoredPosition.x, 0);
        var scroll = ListScroll.GetComponent<ScrollRect>();
        if(scroll == null) { return; }
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1f;
    }

    private List<int> Selected()
    {
        return Enumerable.Range(0, toggles.Count).Where(i => toggles[i].isOn).ToList();
    }

    private void UpdateConfirm()
    {
        var selected = Selected();
        ButtonA.interactable = optionalChecks || selected.Count > 0;
        if(confirmLabelFor != null) { LabelA.text = selected.Count == 0 ? baseConfirmLabel : confirmLabelFor(selected); }
    }

    //Long names shrink to fit their box (two lines at most) instead of running outside it
    private static void Fit(Text text, string value, int minSize, int maxSize)
    {
        text.text = value;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = minSize;
        text.resizeTextMaxSize = maxSize;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
    }

    private static readonly Vector2 SmallBox = new Vector2(760f, 360f);
    private Vector2? normalBox;
    private (bool, bool)? scrollDefaults;

    //Checkbox-only dialogs (tips) get a small box; everything else keeps the usual size
    private void SizeBox(bool small)
    {
        var box = (RectTransform)Root.transform.Find("Box");
        if(box == null) { return; }
        if(normalBox == null) { normalBox = box.sizeDelta; }
        box.sizeDelta = small ? SmallBox : normalBox.Value;

        //One checkbox never needs scrolling: no scroll bars on the small box
        var scroll = ListScroll.GetComponent<ScrollRect>();
        if(scroll != null)
        {
            if(scrollDefaults == null) { scrollDefaults = (scroll.vertical, scroll.horizontal); }
            scroll.vertical = !small && scrollDefaults.Value.Item1;
            scroll.horizontal = !small && scrollDefaults.Value.Item2;
        }
        //Lists only scroll up and down: the sideways bar covered the last row
        if(scroll != null) { scroll.horizontal = false; scroll.horizontalScrollbar = null; }
        foreach(Transform child in ListScroll.transform)
        {
            if(child.name.StartsWith("Scrollbar")) { child.gameObject.SetActive(!small && !child.name.Contains("Horizontal")); }
        }
    }

    private void Clear()
    {
        optionalChecks = false;
        foreach(var item in items) { Destroy(item); }
        items.Clear();
        toggles.Clear();
        confirmLabelFor = null;
        pickSprites.Clear();
        if(viewButton != null) { viewButton.gameObject.SetActive(false); }
        if(hoverPreview != null) { hoverPreview.gameObject.SetActive(false); }
        ButtonA.interactable = true;
        ButtonAll.gameObject.SetActive(false);
        ButtonNone.gameObject.SetActive(false);
    }

    //The cancel button (ButtonB) in red with white text, or back to its normal look
    private void SetCancelRed(bool red)
    {
        var image = ButtonB.GetComponent<Image>();
        if(!capturedCancel)
        {
            capturedCancel = true;
            defaultCancelColor = image.color;
            defaultCancelLabelColor = LabelB.color;
        }
        image.color = red ? CancelRed : defaultCancelColor;
        LabelB.color = red ? Color.white : defaultCancelLabelColor;
    }

    //A single visible button is centered; two sit side by side
    private void CenterButtons()
    {
        var both = ButtonA.gameObject.activeSelf && ButtonB.gameObject.activeSelf;
        Place(ButtonA, both ? -170f : 0f);
        Place(ButtonB, both ? 170f : 0f);
    }

    private static void Place(Button button, float x)
    {
        var rt = (RectTransform)button.transform;
        rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
    }

    private const float PlainBodyHeight = 400f;
    private const float ListBodyHeight = 84f;

    //Above a list the intro gets two lines and shrinks to fit; a plain dialog gets the whole box
    private void Prepare(string title, string body, bool aboveList)
    {
        Clear();
        TitleText.text = title;
        BodyText.text = body;
        SetCancelRed(false);

        var rt = (RectTransform)BodyText.transform;
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, aboveList ? ListBodyHeight : PlainBodyHeight);
        BodyText.resizeTextForBestFit = aboveList;
        BodyText.resizeTextMinSize = 11;
        BodyText.resizeTextMaxSize = 17;
        BodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        BodyText.verticalOverflow = aboveList ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
    }

    private void Bind(Button button, Text label, string text, Action action)
    {
        BindRaw(button, label, text, text == null ? (Action)null : () => { Hide(); action?.Invoke(); });
    }

    private static void BindRaw(Button button, Text label, string text, Action onClick)
    {
        button.onClick.RemoveAllListeners();
        button.gameObject.SetActive(text != null);
        if(text == null) { return; }
        label.text = text;
        button.onClick.AddListener(() => onClick());
    }
}
