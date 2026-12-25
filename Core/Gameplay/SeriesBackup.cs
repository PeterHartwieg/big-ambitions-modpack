using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HardModePatch.Core
{
    // One setting the series button wrote: what was stored under the key before (null: nothing, the mod's default
    // applied) and what the button stored instead.
    public sealed class SeriesBackupEntry
    {
        public readonly string Key;
        public readonly int? Before;
        public readonly int Written;
        public SeriesBackupEntry(string key, int? before, int written) { Key = key; Before = before; Written = written; }
    }

    // The settings from before the button, kept as one string next to the settings themselves. Entries hold the whole
    // PlayerPrefs key, so a value can be put back while its mod isn't loaded.
    // Format: "hmp-series-backup 1", then a line per entry: before ("-" for nothing stored), written, escaped key.
    public static class SeriesBackup
    {
        // Not an "m:<modId>:<optionId>" key: the game's own "reset category" clears those.
        public const string StoreKey = "HardModePatch.SeriesBackup";
        const string Header = "hmp-series-backup 1";

        public static string Encode(IEnumerable<SeriesBackupEntry> entries)
        {
            var text = new StringBuilder(Header);
            foreach (var e in entries)
                text.Append('\n').Append(e.Before.HasValue ? Number(e.Before.Value) : "-")
                    .Append(' ').Append(Number(e.Written)).Append(' ').Append(Uri.EscapeDataString(e.Key));
            return text.ToString();
        }

        // The entries; none for a missing backup, null for one this version can't read.
        public static List<SeriesBackupEntry> Decode(string text)
        {
            var entries = new List<SeriesBackupEntry>();
            if (string.IsNullOrEmpty(text)) return entries;
            var lines = text.Split('\n');
            if (lines[0] != Header) return null;
            foreach (string line in lines.Skip(1))
            {
                var parts = line.Split(' ');
                int before = 0, written;
                if (parts.Length != 3 || parts[2].Length == 0 || !Parse(parts[1], out written)) return null;
                if (parts[0] != "-" && !Parse(parts[0], out before)) return null;
                string key = Uri.UnescapeDataString(parts[2]);
                if (entries.Any(e => e.Key == key)) return null;
                entries.Add(new SeriesBackupEntry(key, parts[0] == "-" ? (int?)null : before, written));
            }
            return entries;
        }

        static string Number(int value) { return value.ToString(CultureInfo.InvariantCulture); }
        static bool Parse(string text, out int value) { return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value); }
    }
}
