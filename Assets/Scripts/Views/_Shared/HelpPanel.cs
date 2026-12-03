using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.UI;

//Loads static content (music, characters, voice) & Populates UI elements
public class HelpPanel : MonoBehaviour
{
    public RectTransform InnerHelpPanelRect;
    public float HelpPanelTransitionSpeed;
    private Vector2 HelpPanelTransitionVector;
    private GameObject HelpPanelTextGroup;
    private Vector2 InitialHelpPanelSizeDelta;
    public string SoundFXName;
    public bool IsHelpOpen;
    public bool IsHelpTransitionComplete;

    // Start is called before the first frame update
    public void Initialize(string soundFXName)
    {
        HelpPanelTextGroup = InnerHelpPanelRect.transform.GetChild(0).gameObject;
        InitialHelpPanelSizeDelta = new Vector2(InnerHelpPanelRect.sizeDelta.x, InnerHelpPanelRect.sizeDelta.y);
        HelpPanelTransitionVector = new Vector2(InnerHelpPanelRect.sizeDelta.x * HelpPanelTransitionSpeed,
            InnerHelpPanelRect.sizeDelta.y * HelpPanelTransitionSpeed);

        SoundFXName = soundFXName;
        ApplyContent();

        IsHelpOpen = false;
        IsHelpTransitionComplete = true;
    }
    public void OnToggleHelp()
    {
        if(!IsHelpTransitionComplete) { return; }

        if(!IsHelpOpen) {
            if(!string.IsNullOrWhiteSpace(SoundFXName)) {
                MainController.MC.SFXAudioPlayer.clip = AudioLibrary.AL.GetAudioClipByName(SoundFXName);
                MainController.MC.SFXAudioPlayer.Stop();
                MainController.MC.SFXAudioPlayer.Play();
            }

            InnerHelpPanelRect.sizeDelta = Vector2.zero;
            HelpPanelTextGroup.gameObject.SetActive(false);
            gameObject.SetActive(true);
            //Drawn above everything else, so the artist link and other corner buttons do not poke through the help box
            transform.SetAsLastSibling();

            IsHelpOpen = true;
            IsHelpTransitionComplete = false;
            MainController.MC.UpdateDelegate += TransitionHelpPanel;
        }
        else {
            IsHelpOpen = false;
            IsHelpTransitionComplete = false;
            MainController.MC.UpdateDelegate += TransitionHelpPanel;

            HelpPanelTextGroup.gameObject.SetActive(false);
        }
    }

    private void TransitionHelpPanel()
    {
        if(IsHelpOpen) 
        {
            InnerHelpPanelRect.sizeDelta += HelpPanelTransitionVector;

            if(InnerHelpPanelRect.sizeDelta.y >= InitialHelpPanelSizeDelta.y)
            {
                InnerHelpPanelRect.sizeDelta.Set(InitialHelpPanelSizeDelta.x, InitialHelpPanelSizeDelta.y);
                HelpPanelTextGroup.gameObject.SetActive(true);
                IsHelpTransitionComplete = true;
                MainController.MC.UpdateDelegate -= TransitionHelpPanel;
            }
        } 
        else 
        {
            InnerHelpPanelRect.sizeDelta -= HelpPanelTransitionVector;

            if(InnerHelpPanelRect.sizeDelta.y <= 0)
            {
                InnerHelpPanelRect.sizeDelta.Set(0, 0);
                gameObject.SetActive(false);
                IsHelpTransitionComplete = true;
                MainController.MC.UpdateDelegate -= TransitionHelpPanel;
            }
        }
    }

    //--Help text written for this device--
    private void ApplyContent()
    {
        var group = HelpPanelTextGroup.transform;
        var platform = HelpPlatformInfo.Current;
        if(group.Find("KeyboardSection") != null) { ApplyPlayHelp(group, platform); }
        else if(group.Find("CreatePresetSection") != null) { ApplyMenuHelp(group, platform); }
    }

    //Playing: the old key list and mode pictures give way to generated text (controls and poses on the left, modes on the right)
    private void ApplyPlayHelp(Transform group, HelpPlatform platform)
    {
        var keyboard = group.Find("KeyboardSection");
        var template = keyboard.Find("KeysText").GetComponent<Text>();
        keyboard.gameObject.SetActive(false);
        var blocks = group.Find("BlockSection");
        if(blocks != null) { blocks.gameObject.SetActive(false); }

        NewColumn(group, template, "HelpControlsText", HelpContent.PlayControls(platform) + "\n\n" + HelpContent.PlayPoses(platform), -405f);
        NewColumn(group, template, "HelpModesText", HelpContent.PlayModes(), 405f);
    }

    private static void NewColumn(Transform group, Text template, string name, string content, float x, int fontSize = 20)
    {
        var text = Instantiate(template, group);
        text.name = name;
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(x, 325f);
        rt.sizeDelta = new Vector2(740f, 640f);
        text.text = content;
        text.fontSize = fontSize;
        text.lineSpacing = 1.1f;
        text.alignment = TextAnchor.UpperLeft;
        //Best fit picks the biggest size that still shows everything in the box
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 10;
        text.resizeTextMaxSize = fontSize;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.supportRichText = true;
        text.gameObject.SetActive(true);
    }

    //Mod manager: the preset notes move into a left column (their own wording), and a right column explains importing, exporting and the buttons
    private void ApplyMenuHelp(Transform group, HelpPlatform platform)
    {
        string Read(string section, string label, string body)
        {
            var l = group.Find(section + "/" + label);
            var t = group.Find(section + "/" + body);
            var heading = l != null ? l.GetComponent<Text>().text.Trim().TrimEnd(':') : string.Empty;
            var content = t != null ? t.GetComponent<Text>().text.Trim() : string.Empty;
            return "<b>" + heading + "</b>\n" + content;
        }

        var template = group.Find("CreatePresetSection/CreatePresetTxt")?.GetComponent<Text>();
        if(template == null) { return; }
        var left = Read("CreatePresetSection", "CreatePresetLabel", "CreatePresetTxt") + "\n\n" +
                   Read("EditPresetSection", "EditPresetLabel", "EditPresetTxt") + "\n\n" +
                   Read("WarningSection", "WarningLabel", "WarningTxt").Replace("\r", string.Empty);

        //The clones are made before the old texts are hidden, so they start out visible
        NewColumn(group, template, "HelpPresetsText", left, -405f, 19);
        NewColumn(group, template, "HelpTipsText", HelpContent.MenuTips(platform), 405f, 19);
        foreach(var name in new[] { "CreatePresetSection", "EditPresetSection", "WarningSection", "HelpMsgTxt" })
        {
            var old = group.Find(name);
            if(old != null) { old.gameObject.SetActive(false); }
        }
    }
}
