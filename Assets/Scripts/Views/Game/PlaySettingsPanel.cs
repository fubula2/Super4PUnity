using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

//The settings window, used by the title menu and by the player (gear buttons). It is a list of buttons; each shows
//its current choice ("Screen: Landscape") and changes it when pressed. Who opens it decides which rows it has.
public class PlaySettingsPanel : MonoBehaviour
{
    public class Row
    {
        public Func<string> Label;
        public Action Click;
        public Text Text;
        public RectTransform Widget;   //a ready-made control (a drop-down) shown at the row's right, with Label as its name on the left
        public Action OnShow;
        public bool CloseFirst;   //the action opens a pop-up, so the settings window steps aside first
    }

    private GameObject root;
    private RectTransform box;
    private Font font;
    private List<Row> rows;
    private Func<string> hint;
    private Text hintText;
    private float boxHeight;

    private static readonly Color Yellow = new Color(0.96f, 0.8f, 0.25f, 1f);
    private static readonly Color Brown = new Color(0.3f, 0.22f, 0.05f, 1f);
    private const float BoxWidth = 840f;
    private const float RowStep = 100f;
    private const float HintHeight = 150f;

    public bool IsOpen => root != null && root.activeSelf;

    public static PlaySettingsPanel Create(Transform parent, Font font, List<Row> rows, Func<string> hint)
    {
        var go = new GameObject("Settings", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var panel = go.AddComponent<PlaySettingsPanel>();
        panel.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        panel.rows = rows;
        panel.hint = hint;
        panel.Build();
        return panel;
    }

    public void Show()
    {
        Refresh();
        root.transform.SetAsLastSibling();
        root.SetActive(true);
        //The window must fit the screen when the canvas is narrow or short
        var rect = ((RectTransform)root.transform).rect;
        var scale = Mathf.Min(1f, (rect.width - 40f) / BoxWidth, (rect.height - 40f) / boxHeight);
        box.localScale = new Vector3(scale, scale, 1f);
    }

    public void Hide() { root.SetActive(false); }

    private void Build()
    {
        root = gameObject;
        var rt = (RectTransform)root.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        root.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);   //covers the whole screen and keeps taps from reaching what is behind

        boxHeight = 190f + rows.Count * RowStep + (hint == null ? 0f : HintHeight) + 130f;
        box = NewRect("Box", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BoxWidth, boxHeight));
        box.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.05f, 0.22f, 1f);

        //Rows are placed from the top of the box, each with its own room so nothing overlaps
        NewText("Title", box, "Settings", Yellow, 46, TextAnchor.MiddleCenter, -60f, 80f);
        var y = -160f;
        foreach(var row in rows)
        {
            var r = row;
            if(r.Widget != null)
            {
                r.Text = NewText("RowName", box, string.Empty, Yellow, 32, TextAnchor.MiddleLeft, y, 70f);
                var nrt = r.Text.rectTransform; nrt.anchoredPosition = new Vector2(-170f, y); nrt.sizeDelta = new Vector2(300f, 70f);
                var wrt = r.Widget;
                wrt.SetParent(box, false);
                wrt.anchorMin = wrt.anchorMax = new Vector2(0.5f, 1f); wrt.pivot = new Vector2(0.5f, 0.5f);
                wrt.sizeDelta = new Vector2(320f, 70f);
                wrt.anchoredPosition = new Vector2(160f, y);
                wrt.localScale = Vector3.one;
            }
            else { NewButton(box, y, "Row", out r.Text, () => { if(r.CloseFirst) { Hide(); } r.Click(); Refresh(); }); }
            y -= RowStep;
        }
        if(hint != null) { hintText = NewText("Hint", box, hint(), Color.white, 24, TextAnchor.UpperCenter, y - 25f, HintHeight - 30f); }
        NewButton(box, 75f - boxHeight, "CloseBtn", out var closeLabel, Hide, 300f);
        closeLabel.text = "Close";
        root.SetActive(false);
    }

    private void Refresh()
    {
        foreach(var row in rows) { row.Text.text = row.Label(); row.OnShow?.Invoke(); }
        if(hintText != null) { hintText.text = hint(); }
    }

    private RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    //Text centred on y (negative = down from the top of the box)
    private Text NewText(string name, Transform parent, string text, Color color, int size, TextAnchor align, float y, float height)
    {
        var rt = NewRect(name, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(BoxWidth - 80f, height));
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font; t.text = text; t.color = color; t.fontSize = size; t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size;
        t.raycastTarget = false;
        return t;
    }

    private Button NewButton(Transform parent, float y, string name, out Text label, Action onClick, float width = 640f)
    {
        var rt = NewRect(name, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(width, 80f));
        var image = rt.gameObject.AddComponent<Image>();
        image.color = Yellow;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = image;
        b.onClick.AddListener(() => onClick());
        label = NewText("Text", rt, string.Empty, Brown, 32, TextAnchor.MiddleCenter, 0f, 70f);
        var lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = new Vector2(16f, 6f); lrt.offsetMax = new Vector2(-16f, -6f);
        return b;
    }
}
