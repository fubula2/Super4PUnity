using System;
using UnityEngine;
using UnityEngine.EventSystems;

//Tells its owner when the pointer comes over this control or leaves it
public class HoverNotice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Action Entered;
    public Action Exited;

    public void OnPointerEnter(PointerEventData eventData) { Entered?.Invoke(); }
    public void OnPointerExit(PointerEventData eventData) { Exited?.Invoke(); }
}
