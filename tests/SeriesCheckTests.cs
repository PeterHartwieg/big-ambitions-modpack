using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using HardModePatch.Core;
using HARTModPack.Core;
using Xunit;

public class SeriesCheckTests
{
    // Every series option, registered by its owner the way the real mods do.
    static List<FoundOption> Registered(Func<SeriesOption, bool>? keep = null)
    {
        return SeriesSettings.Options.Where(o => keep == null || keep(o)).Select(o => new FoundOption(o.Owner, "id-" + o.Owner, o.Id, o.Kind, 0, o.Kind == OptionKind.Toggle ? 1 : 10)).ToList();
    }

    static SeriesReport Report(IList<FoundOption> registered, params (string Id, int Value)[] changed)
    {
        return SeriesCheck.Compare(SeriesSettings.Options, registered, found =>
        {
            foreach (var c in changed) if (c.Id == found.Id) return c.Value;
            return SeriesSettings.Options.Single(o => o.Owner == found.Owner && o.Id == found.Id).Value;
        });
    }

    static List<string> Lines(SeriesReport report, Func<FoundOption, string>? name = null, Func<FoundOption, int, string>? choice = null)
    {
        return SeriesCheck.Lines(report, name ?? (f => null!), choice ?? ((f, i) => null!));
    }

    static int Total => SeriesSettings.Options.Length;

    [Fact]
    public void Matching_values_read_as_one_plain_line_per_mod()
    {
        var report = Report(Registered());
        Assert.Equal((Total, 0, 0), (report.Set, report.Different, report.Unavailable));
        var lines = Lines(report);
        Assert.Equal("Series settings: all " + Total + " match the series.", lines[0]);
        Assert.Equal("HART. Mod Pack: 8 of 8 match", lines[1]);
        Assert.Single(SeriesCheck.LogLines(report));
    }

    [Fact]
    public void Differences_show_the_label_and_the_value_the_player_has()
    {
        var report = Report(Registered(), ("camera_enabled", 1), ("economy", 0), ("crime_frequency", 3), ("event_frequency", 0));
        Assert.Equal(4, report.Different);
        var lines = Lines(report, f => f.Id == "camera_enabled" ? "Third-person <b>camera</b>" : null!, (f, i) => new[] { "Very Frequent", "Frequent", "Balanced" }[i]);
        Assert.Equal("Series settings: " + (Total - 4) + " of " + Total + " match the series, 4 differ. Apply sets them at the main menu.", lines[0]);
        Assert.Contains(lines, l => l.EndsWith("Different: Third-person camera (on), crime_frequency (3, series 1), economy (off)"));
        Assert.Contains("Dynamic Rivals: 6 of 7 match. Different: event_frequency (Very Frequent, series Balanced)", lines);
        Assert.Contains(SeriesCheck.LogLines(report), l => l == "Series settings that differ, Dynamic Rivals: event_frequency 0 (series 2).");
    }

    [Fact]
    public void A_long_list_is_cut_on_the_page_and_complete_in_the_log()
    {
        var ids = new[] { "economy", "utilities", "family", "social", "civic", "jobs" };
        var report = Report(Registered(), ids.Select(i => (i, 0)).ToArray());
        Assert.Contains(Lines(report), l => l.EndsWith(" and 2 more"));
        Assert.All(ids, id => Assert.Contains(SeriesCheck.LogLines(report), l => l.Contains(id + " 0 (series 1)")));
    }

    [Fact]
    public void Four_long_labels_stay_bounded_and_on_one_paragraph()
    {
        // The Mods page row grows with its text, so the text itself must stay bounded and free of its own line breaks.
        var report = Report(Registered(), SeriesSettings.Options.Where(o => o.Kind == OptionKind.Toggle).Select(o => (o.Id, 1 - o.Value)).ToArray());
        var lines = Lines(report, f => new string('W', 40) + "\n" + new string('i', 200));
        Assert.All(lines, l => Assert.DoesNotContain('\n', l));
        Assert.All(lines, l => Assert.InRange(l.Length, 1, 360));
        Assert.Contains(lines, l => l.StartsWith("HART. Mod Pack: 0 of 8 match.") && l.EndsWith(" and 4 more"));
    }

    [Theory]
    [InlineData(54f, 54f, 0f)]    // one line keeps the game's row
    [InlineData(54f, 108f, 54f)]
    [InlineData(54f, 270f, 216f)] // five lines, the overlap seen at 960x540
    [InlineData(54f, 0f, 0f)]     // empty text never shrinks a row
    [InlineData(54f, float.NaN, 0f)]
    [InlineData(54f, float.PositiveInfinity, 0f)]
    public void A_row_grows_by_its_extra_lines_only(float oneLine, float wrapped, float extra)
    {
        Assert.Equal(extra, RowLayout.ExtraHeight(oneLine, wrapped));
    }

    [Fact]
    public void A_loaded_HardModePatch_gives_one_line_with_the_reason()
    {
        Assert.Equal("Series check paused: HardModePatch 0.5.0 manages these settings", Texts.SeriesPaused("0.5.0"));
        Assert.Equal("Series check paused: HardModePatch manages these settings", Texts.SeriesPaused(null!));
        // The page reads it from the same table as the comparison.
        var table = JsonDocument.Parse(LocaleFile.Build(new[] { "status" }, new[] { Texts.SeriesPaused("0.5.0") })).RootElement;
        Assert.Equal(Texts.SeriesPaused("0.5.0"), table.GetProperty(LocaleFile.SeriesKey(0)).GetString());
    }

    [Fact]
    public void The_number_of_lines_never_depends_on_the_values()
    {
        int count = Lines(Report(Registered())).Count;
        Assert.Equal(count, Lines(Report(Registered(), ("economy", 0), ("rival_preset", 2))).Count);
        Assert.Equal(count, Lines(Report(new List<FoundOption>())).Count);
        Assert.Equal(count, Lines(Report(Registered(o => o.Owner != SeriesSettings.Rlo))).Count);
        // RLO 1.0's option set: offence_* instead of player_offences, factory_diplomas left out.
        var rlo1 = Registered(o => o.Id != "player_offences");
        rlo1.AddRange(RloLine.Offences.Select(id => new FoundOption(SeriesSettings.Rlo, "id-" + SeriesSettings.Rlo, id, OptionKind.Toggle, 0, 1)));
        var report = SeriesCheck.Compare(RloLine.SeriesOptions(rlo1, true), rlo1, f => 0);
        Assert.Equal(0, report.Unavailable);
        Assert.Equal(count, Lines(report).Count);
    }

    [Fact]
    public void A_missing_mod_and_a_missing_option_are_not_differences()
    {
        var report = Report(Registered(o => o.Owner != SeriesSettings.DynamicRivals && o.Id != "economy"));
        Assert.Equal(0, report.Different);
        Assert.Equal(8, report.Unavailable);
        var lines = Lines(report);
        Assert.DoesNotContain("Apply", lines[0]);
        Assert.Contains("Dynamic Rivals: not loaded, or its options weren't found", lines);
        Assert.Contains(lines, l => l.StartsWith("Real Life Overhaul:") && l.EndsWith(". Not found: 1"));
        Assert.Contains("Series settings not found: Dynamic Rivals isn't loaded or has no options.", SeriesCheck.LogLines(report));
    }

    [Theory]
    [InlineData(OptionKind.Toggle, 0, 1, 7, 0, 1)]
    [InlineData(OptionKind.Slider, 1, 10, 0, 5, 1)]
    [InlineData(OptionKind.Slider, 1, 10, 40, 5, 10)]
    [InlineData(OptionKind.Dropdown, 0, 4, 99, 2, 2)]
    [InlineData(OptionKind.Dropdown, 0, 4, -1, 2, 2)]
    [InlineData(OptionKind.Dropdown, 0, 4, 3, 2, 3)]
    public void Stored_values_count_the_way_the_games_controls_read_them(OptionKind kind, int min, int max, int stored, int fallback, int expected)
    {
        Assert.Equal(expected, SeriesCheck.Effective(new FoundOption("o", "m", "i", kind, min, max), stored, fallback));
    }

    [Fact]
    public void Reminder_only_shows_while_the_button_has_something_to_set()
    {
        var differs = Report(Registered(), ("economy", 0));
        var matches = Report(Registered());
        var partlyMissing = Report(Registered(o => o.Owner != SeriesSettings.Rlo));
        Assert.Equal(ReminderAction.Show, NoticePolicy.Reminder(null!, true, false, differs));
        Assert.Equal(ReminderAction.Settle, NoticePolicy.Reminder(null!, true, false, matches));
        Assert.Equal(ReminderAction.None, NoticePolicy.Reminder(null!, true, false, partlyMissing));
        Assert.Equal(ReminderAction.Show, NoticePolicy.Reminder(null!, true, false, null!));
        // Once per pack version, never with a restart pending or the gameplay paused.
        Assert.Equal(ReminderAction.None, NoticePolicy.Reminder(Pack.Version, true, false, differs));
        Assert.Equal(ReminderAction.None, NoticePolicy.Reminder(null!, true, true, differs));
        Assert.Equal(ReminderAction.None, NoticePolicy.Reminder(null!, false, false, matches));
    }

    [Fact]
    public void Reminder_text_counts_the_differences()
    {
        Assert.StartsWith("HART. Mod Pack: 1 of " + Total + " series settings differs from the series. Apply them once from Settings > Mods >", Texts.SettingsReminder(Report(Registered(), ("economy", 0))));
        Assert.StartsWith("HART. Mod Pack: apply the series settings once from Settings > Mods >", Texts.SettingsReminder());
    }

    [Fact]
    public void Series_lines_share_the_status_table_under_their_own_keys()
    {
        var table = JsonDocument.Parse(LocaleFile.Build(new[] { "status" }, new[] { "a \"b\"", "c" })).RootElement;
        Assert.Equal("status", table.GetProperty(LocaleFile.Key(0)).GetString());
        Assert.Equal("a \"b\"", table.GetProperty(LocaleFile.SeriesKey(0)).GetString());
        Assert.Equal("c", table.GetProperty(LocaleFile.SeriesKey(1)).GetString());
        Assert.Equal(LocaleFile.SeriesKey(1), LocaleFile.SeriesKey(1).ToLowerInvariant());
        Assert.Equal(3, table.EnumerateObject().Count());
    }
}
