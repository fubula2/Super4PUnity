using UnityEngine;

//Fits a side drawer (character or pose list) to the video picture, and above the sound bar where they would meet
public static class DrawerFit
{
    private const float ButtonRoom = 200f;   //the Order button hangs below the list and has to stay on screen

    //Where the list starts (units below the parent's top) and how tall it is, for a picture of this height and a sound bar reaching up to barTop (both in screen pixels; 0 = no bar in the way)
    public static (float Top, float Height) For(RectTransform drawer, float pictureHeight, float barTop)
    {
        var parent = (RectTransform)drawer.parent;
        var corners = new Vector3[4];
        parent.GetWorldCorners(corners);
        var scale = Mathf.Max(0.0001f, parent.lossyScale.y);
        var middle = Screen.height / 2f;
        var top = Mathf.Max(0f, (corners[1].y - (middle + pictureHeight / 2f)) / scale);
        var bottom = Mathf.Min((corners[1].y - (middle - pictureHeight / 2f)) / scale, parent.rect.height - ButtonRoom);
        if(barTop > 0f) { bottom = Mathf.Min(bottom, (corners[1].y - barTop) / scale - ButtonRoom); }
        return (top, Mathf.Max(ButtonRoom, bottom - top));
    }

    public static void Place(RectTransform drawer, float top, float height)
    {
        drawer.anchoredPosition = new Vector2(drawer.anchoredPosition.x, -(top + height / 2f));
        drawer.sizeDelta = new Vector2(drawer.sizeDelta.x, height);
        var button = drawer.Find("PlaybackStyleBtn") as RectTransform;
        if(button != null) { button.anchoredPosition = new Vector2(button.anchoredPosition.x, -(height + ButtonRoom) / 2f); }
    }

    //The scrolling content is as tall as its items, and never shorter than the list's window
    public static void SizeContent(RectTransform content, float itemsHeight, float windowHeight)
    {
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(itemsHeight, windowHeight));
    }
}
