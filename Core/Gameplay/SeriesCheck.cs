using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace HardModePatch.Core
{
    // Unavailable: the button would skip it too (mod not loaded, option gone, another type or range).
    public enum SeriesState { Set, Different, Unavailable }

    public sealed class SeriesRow
    {
        public readonly SeriesOption Wanted;
        public readonly SeriesState State;
        public readonly FoundOption Found; // null when unavailable
        public readonly int Current;       // the value the mod plays with; meaningless when unavailable
        public readonly string Reason;     // why it is unavailable, else null

        public SeriesRow(SeriesOption wanted, SeriesState state, FoundOption found, int current, string reason)
        {
            Wanted = wanted; State = state; Found = found; Current = current; Reason = reason;
        }
    }

    public sealed class SeriesReport
    {
        public readonly IList<SeriesRow> Rows;
        public readonly int Set, Different, Unavailable;

        public SeriesReport(IList<SeriesRow> rows)
        {
            Rows = rows;
            Set = rows.Count(r => r.State == SeriesState.Set);
            Different = rows.Count(r => r.State == SeriesState.Different);
            Unavailable = rows.Count(r => r.State == SeriesState.Unavailable);
        }
    }

    // Compares the player's mod options with the values the "Apply HART series settings" button would write. Read-only.
    public static class SeriesCheck
    {
        const int NamedPerMod = 4, NameLength = 60;

        public static SeriesReport Compare(IEnumerable<SeriesOption> options, IList<FoundOption> registered, Func<FoundOption, int> current)
        {
            var rows = new List<SeriesRow>();
            foreach (var wanted in options)
            {
                string reason;
                var found = SeriesSettings.Pick(wanted, registered, out reason);
                if (found == null) { rows.Add(new SeriesRow(wanted, SeriesState.Unavailable, null, 0, reason)); continue; }
                int value = current(found);
                rows.Add(new SeriesRow(wanted, value == wanted.Value ? SeriesState.Set : SeriesState.Different, found, value, null));
            }
            return new SeriesReport(rows);
        }

        // What the game's option controls make of a stored int: any non-zero toggle is on, a slider stops at its ends,
        // and a dropdown index outside the list falls back to the default.
        public static int Effective(FoundOption option, int stored, int defaultValue)
        {
            if (option.Kind == OptionKind.Toggle) return stored != 0 ? 1 : 0;
            if (option.Kind == OptionKind.Slider) return Math.Max(option.Min, Math.Min(option.Max, stored));
            return stored < option.Min || stored > option.Max ? defaultValue : stored;
        }

        // The Mods page lines: a summary, then one line per mod. The number of lines depends only on which mods the series
        // table names, never on the values, so new values can replace the text without rebuilding the options page.
        // name: the option's label on the page; choice: the label of a dropdown entry. Either may return null.
        public static List<string> Lines(SeriesReport report, Func<FoundOption, string> name, Func<FoundOption, int, string> choice)
        {
            var lines = new List<string> { Summary(report) };
            foreach (var mod in report.Rows.GroupBy(r => r.Wanted.Mod)) lines.Add(ModLine(mod.Key, mod.ToList(), name, choice));
            return lines;
        }

        public static string Summary(SeriesReport report)
        {
            int total = report.Rows.Count;
            if (report.Set == total) return "Series settings: all " + total + " match the series.";
            string text = "Series settings: " + report.Set + " of " + total + " match the series";
            if (report.Different > 0) text += ", " + report.Different + (report.Different == 1 ? " differs" : " differ");
            if (report.Unavailable > 0) text += ", " + report.Unavailable + " not found";
            return text + "." + (report.Different > 0 ? " Apply sets them at the main menu." : "");
        }

        static string ModLine(string mod, List<SeriesRow> rows, Func<FoundOption, string> name, Func<FoundOption, int, string> choice)
        {
            var different = rows.Where(r => r.State == SeriesState.Different).ToList();
            int unavailable = rows.Count(r => r.State == SeriesState.Unavailable);
            if (unavailable == rows.Count) return mod + ": not loaded, or its options weren't found";
            string text = mod + ": " + (rows.Count - different.Count - unavailable) + " of " + rows.Count + " match";
            if (different.Count > 0)
            {
                text += ". Different: " + string.Join(", ", different.Take(NamedPerMod).Select(r => Describe(r, name, choice)).ToArray());
                if (different.Count > NamedPerMod) text += " and " + (different.Count - NamedPerMod) + " more";
            }
            if (unavailable > 0) text += ". Not found: " + unavailable;
            return text;
        }

        static string Describe(SeriesRow row, Func<FoundOption, string> name, Func<FoundOption, int, string> choice)
        {
            string label = Clean(name(row.Found)) ?? row.Wanted.Id;
            if (row.Wanted.Kind == OptionKind.Toggle) return label + " (" + (row.Current != 0 ? "on" : "off") + ")";
            string now = null, series = null;
            if (row.Wanted.Kind == OptionKind.Dropdown)
            {
                now = Clean(choice(row.Found, row.Current));
                series = Clean(choice(row.Found, row.Wanted.Value));
            }
            return label + " (" + (now ?? row.Current.ToString()) + ", series " + (series ?? row.Wanted.Value.ToString()) + ")";
        }

        // Another mod's label: without rich text tags, so a shortened one can't leave a tag open, and on one line.
        static string Clean(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return null;
            string text = Regex.Replace(Regex.Replace(label, "<[^<>]*>", ""), "\\s+", " ").Trim();
            if (text.Length == 0) return null;
            return text.Length > NameLength ? text.Substring(0, NameLength - 3).TrimEnd() + "..." : text;
        }

        // Player.log gets every option by ID: the summary, then one line per mod that has something to report.
        public static List<string> LogLines(SeriesReport report)
        {
            var lines = new List<string> { Summary(report) };
            foreach (var mod in report.Rows.GroupBy(r => r.Wanted.Mod))
            {
                var different = mod.Where(r => r.State == SeriesState.Different).Select(r => r.Wanted.Id + " " + r.Current + " (series " + r.Wanted.Value + ")").ToArray();
                if (different.Length > 0) lines.Add("Series settings that differ, " + mod.Key + ": " + string.Join(", ", different) + ".");
                foreach (var reason in mod.Where(r => r.State == SeriesState.Unavailable).Select(r => r.Reason).Distinct())
                    lines.Add("Series settings not found: " + reason + ".");
            }
            return lines;
        }
    }
}
