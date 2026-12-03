using UnityEngine;

//Phones have notches, rounded corners and gesture bars. The controls canvas gets a holder that keeps everything inside the part of
//the screen the phone says is usable (plus a small margin for the rounded corners); the video itself still fills the whole screen.
public static class SafeAreaFitter
{
    public static RectTransform Apply(Canvas canvas)
    {
        var holderObject = new GameObject("SafeArea", typeof(RectTransform));
        var holder = (RectTransform)holderObject.transform;
        holder.SetParent(canvas.transform, false);

        //Existing children move in, in order; their anchors and sizes now refer to the holder
        var children = new Transform[canvas.transform.childCount];
        for(var i = 0; i < children.Length; i++) { children[i] = canvas.transform.GetChild(i); }
        foreach(var child in children)
        {
            if(child == holder) { continue; }
            child.SetParent(holder, false);
        }
        Refresh(holder);
        return holder;
    }

    //The part of the screen to use, as anchors (fractions of the screen), inset by a margin for rounded corners
    public static void Refresh(RectTransform holder)
    {
        if(Screen.width <= 0 || Screen.height <= 0) { return; }
        var safe = Screen.safeArea;
        var margin = Mathf.Max(16f, Screen.dpi * 0.09f);   //about 2 mm
        var xMin = Mathf.Clamp(safe.xMin + margin, 0f, Screen.width);
        var xMax = Mathf.Clamp(safe.xMax - margin, xMin, Screen.width);
        var yMin = Mathf.Clamp(safe.yMin + margin, 0f, Screen.height);
        var yMax = Mathf.Clamp(safe.yMax - margin * 0.5f, yMin, Screen.height);
        holder.anchorMin = new Vector2(xMin / Screen.width, yMin / Screen.height);
        holder.anchorMax = new Vector2(xMax / Screen.width, yMax / Screen.height);
        holder.offsetMin = holder.offsetMax = Vector2.zero;
    }
}
