using System;
using System.Collections.Generic;
using System.Linq;
using HARTModPack.Core;
using Xunit;

public class SaveRecordTests
{
    const string BuildA = "aaaaaaaa11111111aaaaaaaa11111111", BuildB = "bbbbbbbb22222222bbbbbbbb22222222";

    static LoadedCopy Copy(string name, string? version = null, string build = BuildA)
        => new() { AssemblyName = name, InformationalVersion = version, AssemblyVersion = new Version(0, 0, 0, 0), Build = build, Source = ModSource.Workshop };

    static List<MemberStatus> Running(params LoadedCopy[] copies) => StatusEvaluator.Evaluate(new PackSnapshot { Loaded = copies.ToList() });

    static SaveRecord Saved(int day, params LoadedCopy[] copies) => SaveRecord.Next(null!, Running(copies), day);

    static string? NoticeFor(SaveRecord record, List<MemberStatus> now) => SaveCheck.Notice(record, SaveCheck.Compare(record, now));

    [Fact]
    public void Record_survives_the_round_trip_through_the_save()
    {
        var read = SaveRecord.Parse(Saved(12, Copy("RealLifeOverhaul", "1.0.6+abc"), Copy("FoodTrucks")).ToText());
        Assert.True(read.Readable);
        Assert.Equal((Pack.Version, 12, 2), (read.PackVersion, read.Day, read.Members.Count));
        var rlo = read.Find("reallifeoverhaul");
        Assert.Equal(("1.0.6", BuildA, true), (rlo.Version, rlo.Build, rlo.Running));
        Assert.Null(read.Find("FoodTrucks").Version);
    }

    [Fact]
    public void Text_form_is_pinned_because_it_lives_in_saves()
    {
        Assert.Equal("hartmodpack:members", SaveRecord.Key);
        Assert.Equal("1|" + Pack.Version + "|12\nRealLifeOverhaul|1.0.6|" + BuildA + "|0", Saved(12, Copy("RealLifeOverhaul", "1.0.6")).ToText());
    }

    [Fact]
    public void Only_running_pack_members_are_recorded()
    {
        var record = Saved(3, Copy("PersistentCity"), Copy("SomethingElse"), Copy("Bakery"));
        Assert.Equal("Bakery", Assert.Single(record.Members).AssemblyName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("x|1.2.0|4")]
    [InlineData("0|1.2.0|4")]
    [InlineData("1|1.2.0|-4")]
    public void No_record_when_the_first_line_is_unusable(string? text)
    {
        Assert.Null(SaveRecord.Parse(text!));
    }

    [Fact]
    public void Damaged_and_duplicate_lines_are_skipped()
    {
        var record = SaveRecord.Parse("1|1.2.0|4\r\nBakery||" + BuildA + "|0\r\nFoodTrucks|1\n||x|0\nbakery|9|x|0\nRoadster|1|x|soon\n");
        var bakery = Assert.Single(record.Members);
        Assert.Equal(("Bakery", null, BuildA), (bakery.AssemblyName, bakery.Version, bakery.Build));
    }

    [Fact]
    public void A_version_with_separators_cannot_break_the_record()
    {
        var read = SaveRecord.Parse(Saved(2, Copy("Bakery", "1|2\n3"), Copy("Roadster", "1.0.0")).ToText());
        Assert.Equal("1 2 3", read.Find("Bakery").Version);
        Assert.Equal("1.0.0", read.Find("Roadster").Version);
    }

    [Fact]
    public void Unchanged_members_and_new_ones_are_silent()
    {
        var record = Saved(5, Copy("Bakery"));
        var now = Running(Copy("Bakery"), Copy("FoodTrucks"));
        Assert.Empty(SaveCheck.Compare(record, now));
        Assert.Null(NoticeFor(record, now));
        Assert.Contains("unchanged", Assert.Single(SaveCheck.LogLines(record, SaveCheck.Compare(record, now), 5)));
    }

    [Fact]
    public void A_required_member_that_no_longer_runs_is_named()
    {
        string notice = NoticeFor(Saved(5, Copy("Bakery"), Copy("FoodTrucks")), Running(Copy("Bakery")))!;
        Assert.Contains("aren't running now: HART. Street Food.", notice);
        Assert.Contains("leave without saving, turn the mods on, then restart", notice);
        Assert.DoesNotContain("Bakery", notice);
    }

    [Fact]
    public void An_older_member_is_named_with_both_versions()
    {
        string notice = NoticeFor(Saved(5, Copy("RealLifeOverhaul", "1.0.10")), Running(Copy("RealLifeOverhaul", "1.0.9", BuildB)))!;
        Assert.Contains("some mods are older than in this save: Real Life Overhaul 1.0.9 (the save has 1.0.10).", notice);
        Assert.Contains("update the mods", notice);
    }

    [Fact]
    public void Gone_and_older_share_one_notice()
    {
        string notice = NoticeFor(Saved(5, Copy("RealLifeOverhaul", "1.0.6"), Copy("Bakery")), Running(Copy("RealLifeOverhaul", "1.0.5")))!;
        Assert.Contains("running now: Bakery - V1.2. Older than in this save: Real Life Overhaul", notice);
        Assert.Contains("turn the mods on and update them", notice);
    }

    [Fact]
    public void Optional_members_are_only_logged()
    {
        var record = Saved(5, Copy("CameraTools"));
        var changes = SaveCheck.Compare(record, Running());
        Assert.Equal(SaveChangeKind.Gone, Assert.Single(changes).Kind);
        Assert.Null(SaveCheck.Notice(record, changes));
        Assert.Contains(SaveCheck.LogLines(record, changes, 5), l => l.Contains("Camera Tools") && l.Contains("isn't running now"));
    }

    [Fact]
    public void An_update_is_logged_even_when_the_mod_exposes_no_version()
    {
        var record = Saved(5, Copy("FoodTrucks"));
        var changes = SaveCheck.Compare(record, Running(Copy("FoodTrucks", null, BuildB)));
        Assert.Equal(SaveChangeKind.Changed, Assert.Single(changes).Kind);
        Assert.Null(SaveCheck.Notice(record, changes));
        Assert.Contains("Save check: HART. Street Food changed since the last save: build aaaaaaaa to build bbbbbbbb.", SaveCheck.LogLines(record, changes, 5));
    }

    [Fact]
    public void Saving_without_a_member_keeps_the_day_it_went_and_warns_once()
    {
        var first = SaveRecord.Next(Saved(5, Copy("Bakery", "1.2")), Running(), 6);
        var second = SaveRecord.Next(SaveRecord.Parse(first.ToText()), Running(), 9);
        var gone = second.Find("Bakery");
        Assert.Equal((6, "1.2", BuildA), (gone.OffSince, gone.Version, gone.Build));

        var still = SaveCheck.Compare(second, Running());
        Assert.Equal(SaveChangeKind.StillGone, Assert.Single(still).Kind);
        Assert.Null(SaveCheck.Notice(second, still));

        var back = SaveCheck.Compare(second, Running(Copy("Bakery", "1.2")));
        Assert.Equal(SaveChangeKind.Back, Assert.Single(back).Kind);
        Assert.Contains(SaveCheck.LogLines(second, back, 9), l => l.Contains("from day 6"));
        Assert.True(SaveRecord.Next(second, Running(Copy("Bakery", "1.2")), 10).Find("Bakery").Running);
    }

    [Fact]
    public void A_record_from_a_newer_pack_warns_about_the_pack_only()
    {
        var record = SaveRecord.Parse("2|99.0.0|40\nBakery;new;shape");
        Assert.False(record.Readable);
        Assert.Contains("HART. Mod Pack " + Pack.Version + " (the save has 99.0.0)", NoticeFor(record, Running())!);
        Assert.Contains("format this version can't read", Assert.Single(SaveCheck.LogLines(record, new List<SaveChange>(), 40)));
    }

    [Fact]
    public void Saves_made_without_the_pack_are_pointed_out()
    {
        var record = Saved(5, Copy("Bakery"));
        Assert.Contains(SaveCheck.LogLines(record, new List<SaveChange>(), 8), l => l.Contains("day 8") && l.Contains("saved without HART. Mod Pack"));
        Assert.Contains("no record", Assert.Single(SaveCheck.LogLines(null!, new List<SaveChange>(), 8)));
    }

    [Theory]
    [InlineData("1.0.5", "1.0.6", true)]
    [InlineData("1.0.9", "1.0.10", true)]
    [InlineData("1.2", "1.2.0", false)]
    [InlineData("1.2.0", "1.2", false)]
    [InlineData("1.1.0", "1.0.6", false)]
    [InlineData("1.0.0-beta", "1.0.0", false)]
    [InlineData("V1.2", "V1.3", false)]
    [InlineData(null, "1.0.0", false)]
    [InlineData("1.0.0", null, false)]
    public void Older_needs_two_comparable_versions(string? now, string? before, bool older)
    {
        Assert.Equal(older, SaveCheck.IsOlder(now!, before!));
    }
}
