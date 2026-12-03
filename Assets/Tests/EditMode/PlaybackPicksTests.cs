using System.Collections.Generic;
using NUnit.Framework;

public class PlaybackPicksTests
{
    [Test]
    public void Mix_usually_moves_to_the_next_and_wraps()
    {
        Assert.AreEqual(3, RandomMix.Pick(2, 10, RandomMix.LightChance, 0.9, n => 7));
        Assert.AreEqual(0, RandomMix.Pick(9, 10, RandomMix.LightChance, 0.9, n => 7));
    }

    [Test]
    public void Mix_jumps_to_a_random_one_when_the_roll_is_under_the_chance()
    {
        Assert.AreEqual(7, RandomMix.Pick(2, 10, RandomMix.HalfChance, 0.49, n => 7));
        Assert.AreEqual(3, RandomMix.Pick(2, 10, RandomMix.HalfChance, 0.5, n => 7));   //exactly at the chance is "next"
        Assert.AreEqual(0, RandomMix.Pick(0, 0, 0.5, 0.1, n => 7));
    }

    [Test]
    public void Half_is_more_random_than_light()
    {
        Assert.Greater(RandomMix.HalfChance, RandomMix.LightChance);
        Assert.Less(RandomMix.HalfChance, 1.0);
    }

    [Test]
    public void Next_after_skips_disabled_and_reports_none_at_the_end()
    {
        var off = new HashSet<int> { 2, 3 };
        Assert.AreEqual(1, PoseCycle.NextAfter(0, 6, i => !off.Contains(i)));
        Assert.AreEqual(4, PoseCycle.NextAfter(1, 6, i => !off.Contains(i)));
        Assert.AreEqual(-1, PoseCycle.NextAfter(5, 6, i => true));
        Assert.AreEqual(-1, PoseCycle.NextAfter(1, 4, i => !off.Contains(i)));
    }

    [Test]
    public void Cyclic_search_wraps_and_survives_everything_off()
    {
        var off = new HashSet<int> { 4, 5 };
        Assert.AreEqual(0, PoseCycle.NextEnabledCyclic(4, 6, i => !off.Contains(i)));
        Assert.AreEqual(2, PoseCycle.NextEnabledCyclic(2, 6, i => !off.Contains(i)));
        Assert.AreEqual(3, PoseCycle.NextEnabledCyclic(3, 6, i => false));
    }

    [Test]
    public void Random_enabled_only_picks_enabled_poses()
    {
        var off = new HashSet<int> { 0, 1, 3 };
        Assert.AreEqual(2, PoseCycle.RandomEnabled(5, i => !off.Contains(i), n => 0));
        Assert.AreEqual(4, PoseCycle.RandomEnabled(5, i => !off.Contains(i), n => n - 1));
        Assert.AreEqual(3, PoseCycle.RandomEnabled(5, i => false, n => 3));
    }

    [Test]
    public void Keys_use_the_folder_and_file_name()
    {
        Assert.AreEqual("CHAR_A/a01.mp4", DisabledPoses.Key("/mods/CHAR_A/a01.mp4"));
        Assert.AreEqual("CHAR_A/a01.mp4", DisabledPoses.Key("C:\\mods\\CHAR_A\\a01.mp4"));
    }

    [Test]
    public void Toggle_switches_a_clip_off_and_on_again()
    {
        var list = new List<string>();
        Assert.IsTrue(DisabledPoses.Toggle(list, "/m/CHAR_A/a01.mp4"));
        Assert.IsTrue(DisabledPoses.IsDisabled(list, "/other/CHAR_A/A01.MP4"));
        Assert.IsFalse(DisabledPoses.Toggle(list, "/m/CHAR_A/a01.mp4"));
        Assert.AreEqual(0, list.Count);
    }

    [Test]
    public void The_last_enabled_pose_cannot_be_switched_off()
    {
        var clips = new[] { "/m/CHAR_A/a1.mp4", "/m/CHAR_A/a2.mp4" };
        var disabled = new List<string>();
        Assert.IsTrue(DisabledPoses.CanDisable(clips, disabled, clips[0]));
        DisabledPoses.Toggle(disabled, clips[0]);
        Assert.IsFalse(DisabledPoses.CanDisable(clips, disabled, clips[1]));
        Assert.IsTrue(DisabledPoses.CanDisable(new[] { "/m/CHAR_A/a1.mp4", "/m/CHAR_A/a2.mp4", "/m/CHAR_A/a3.mp4" }, disabled, "/m/CHAR_A/a2.mp4"));
    }
}
