using NUnit.Framework;

public class HelpContentTests
{
    [Test]
    public void Computers_get_keys_and_phones_get_touch()
    {
        StringAssert.Contains("[Esc]", HelpContent.PlayControls(HelpPlatform.Windows));
        StringAssert.Contains("[U]", HelpContent.PlayControls(HelpPlatform.Linux));
        StringAssert.DoesNotContain("[Esc]", HelpContent.PlayControls(HelpPlatform.Android));
        StringAssert.Contains("Double-tap", HelpContent.PlayControls(HelpPlatform.Android));
        StringAssert.Contains("Pinch", HelpContent.PlayControls(HelpPlatform.Ios));
    }

    [Test]
    public void Android_mentions_the_back_button_but_iphone_does_not()
    {
        StringAssert.Contains("Back button", HelpContent.PlayControls(HelpPlatform.Android));
        StringAssert.DoesNotContain("Back button", HelpContent.PlayControls(HelpPlatform.Ios));
    }

    [Test]
    public void Mac_text_mentions_the_trackpad_and_the_window_button()
    {
        StringAssert.Contains("trackpad", HelpContent.PlayPoses(HelpPlatform.Mac));
        StringAssert.Contains("green window button", HelpContent.PlayControls(HelpPlatform.Mac));
        StringAssert.DoesNotContain("trackpad", HelpContent.PlayPoses(HelpPlatform.Windows));
    }

    [Test]
    public void Phones_switch_poses_off_by_holding_only()
    {
        var text = HelpContent.PlayPoses(HelpPlatform.Android);
        StringAssert.Contains("Hold a pose", text);
        StringAssert.DoesNotContain("Right-click", text);
    }

    [Test]
    public void Modes_text_uses_the_real_random_chances()
    {
        var text = HelpContent.PlayModes();
        StringAssert.Contains(((int)(RandomMix.LightChance * 100)) + "% chance", text);
        StringAssert.Contains(((int)(RandomMix.HalfChance * 100)) + "% chance", text);
        StringAssert.Contains("Light Random", text);
        StringAssert.Contains("Half Random", text);
    }

    [Test]
    public void Menu_tips_differ_per_device()
    {
        StringAssert.Contains("Export", HelpContent.MenuTips(HelpPlatform.Windows));
        StringAssert.DoesNotContain("Export:", HelpContent.MenuTips(HelpPlatform.Android));
        StringAssert.Contains("share a .zip", HelpContent.MenuTips(HelpPlatform.Android));
        StringAssert.DoesNotContain("share a .zip", HelpContent.MenuTips(HelpPlatform.Mac));
    }
}
