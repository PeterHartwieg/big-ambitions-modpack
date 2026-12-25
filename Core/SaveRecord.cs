using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HARTModPack.Core
{
    // One pack member as a save last saw it.
    public sealed class SavedMember
    {
        public string AssemblyName;
        public string Version;  // null when the member exposes none
        public string Build;    // the DLL's module version ID: tells two builds apart when the version doesn't
        public int OffSince;    // the day of the first save made without it; 0 while it runs

        public bool Running { get { return OffSince == 0; } }
    }

    // The pack members a save was last played with, kept in the save itself. Written on every save, compared when the
    // save loads. Text form, one line each:
    //   1|<pack version>|<day>
    //   <assembly name>|<version>|<build>|<off since day, 0 while it runs>
    public sealed class SaveRecord
    {
        public const string Key = "hartmodpack:members";
        public const int Format = 1;

        public string PackVersion;
        public int Day;
        public bool Readable = true;    // false: written by a newer pack in a format this one can't read
        public List<SavedMember> Members = new List<SavedMember>();

        // The record for a save made now. A recorded member that isn't running stays in it with the day it was first
        // missing, so a later load can still tell that the save went on without it.
        public static SaveRecord Next(SaveRecord previous, IEnumerable<MemberStatus> statuses, int day)
        {
            var next = new SaveRecord { PackVersion = Pack.Version, Day = day };
            foreach (var status in statuses)
            {
                if (status.State == MemberState.On)
                {
                    next.Members.Add(new SavedMember { AssemblyName = status.Member.AssemblyName, Version = status.Version, Build = status.Build });
                    continue;
                }
                var before = previous == null ? null : previous.Find(status.Member.AssemblyName);
                if (before == null) continue;
                next.Members.Add(new SavedMember
                {
                    AssemblyName = status.Member.AssemblyName,
                    Version = before.Version,
                    Build = before.Build,
                    OffSince = before.Running ? Math.Max(day, 1) : before.OffSince
                });
            }
            return next;
        }

        public SavedMember Find(string assemblyName)
        {
            return Members.FirstOrDefault(m => StatusEvaluator.Same(m.AssemblyName, assemblyName));
        }

        public string ToText()
        {
            var text = new StringBuilder();
            text.Append(Number(Format)).Append('|').Append(Field(PackVersion)).Append('|').Append(Number(Day));
            foreach (var m in Members)
                text.Append('\n').Append(Field(m.AssemblyName)).Append('|').Append(Field(m.Version)).Append('|').Append(Field(m.Build)).Append('|').Append(Number(m.OffSince));
            return text.ToString();
        }

        // Null when there is no record or its first line can't be read. A damaged member line is skipped.
        public static SaveRecord Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var lines = text.Split('\n');
            var head = lines[0].TrimEnd('\r').Split('|');
            int format, day;
            if (head.Length < 3 || !TryNumber(head[0], out format) || format < 1 || !TryNumber(head[2], out day)) return null;
            var record = new SaveRecord { PackVersion = Text(head[1]), Day = day, Readable = format == Format };
            if (!record.Readable) return record;
            foreach (string line in lines.Skip(1))
            {
                var parts = line.TrimEnd('\r').Split('|');
                int off;
                if (parts.Length != 4 || Text(parts[0]) == null || !TryNumber(parts[3], out off) || record.Find(parts[0]) != null) continue;
                record.Members.Add(new SavedMember { AssemblyName = parts[0], Version = Text(parts[1]), Build = Text(parts[2]), OffSince = off });
            }
            return record;
        }

        // The separators can't appear in a field: a version string is another author's free text.
        static string Field(string value)
        {
            return value == null ? "" : value.Replace('|', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim();
        }

        static string Text(string value) { return value.Length == 0 ? null : value; }
        static string Number(int value) { return value.ToString(CultureInfo.InvariantCulture); }

        static bool TryNumber(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }

    public enum SaveChangeKind
    {
        Gone,       // ran at the last save, isn't running now
        StillGone,  // was already off at the last save
        Back,       // runs again after saves without it
        Older,      // an older version than the save's
        Changed     // another version or another build
    }

    public sealed class SaveChange
    {
        public SaveChangeKind Kind;
        public MemberStatus Now;
        public SavedMember Before;
    }

    public static class SaveCheck
    {
        // What differs between the members a save was last played with and the ones running now. A member the save has
        // never seen isn't a difference: adding a mod is how every save starts.
        public static List<SaveChange> Compare(SaveRecord record, IEnumerable<MemberStatus> statuses)
        {
            var changes = new List<SaveChange>();
            if (record == null || !record.Readable) return changes;
            foreach (var now in statuses)
            {
                var before = record.Find(now.Member.AssemblyName);
                if (before == null) continue;
                bool on = now.State == MemberState.On;
                SaveChangeKind kind;
                if (!on) kind = before.Running ? SaveChangeKind.Gone : SaveChangeKind.StillGone;
                else if (IsOlder(now.Version, before.Version)) kind = SaveChangeKind.Older;
                else if (!before.Running) kind = SaveChangeKind.Back;
                else if (!string.Equals(now.Version, before.Version, StringComparison.OrdinalIgnoreCase)
                    || (now.Build != null && before.Build != null && !string.Equals(now.Build, before.Build, StringComparison.OrdinalIgnoreCase))) kind = SaveChangeKind.Changed;
                else continue;
                changes.Add(new SaveChange { Kind = kind, Now = now, Before = before });
            }
            return changes;
        }

        // The player hears about required members only; Player.log has the rest. Null when there is nothing to say.
        public static string Notice(SaveRecord record, IEnumerable<SaveChange> changes)
        {
            var required = changes.Where(c => c.Now.Member.Required).ToList();
            var gone = required.Where(c => c.Kind == SaveChangeKind.Gone).Select(c => c.Now.Member.Title).ToList();
            var older = required.Where(c => c.Kind == SaveChangeKind.Older)
                .Select(c => c.Now.Member.Title + " " + c.Now.Version + " (the save has " + c.Before.Version + ")").ToList();
            if (record != null && IsOlder(Pack.Version, record.PackVersion)) older.Add("HART. Mod Pack " + Pack.Version + " (the save has " + record.PackVersion + ")");
            if (gone.Count == 0 && older.Count == 0) return null;
            var text = new StringBuilder("HART. Mod Pack: ");
            if (gone.Count > 0) text.Append("this save was last played with mods that aren't running now: ").Append(string.Join(", ", gone.ToArray())).Append(". ");
            if (older.Count > 0) text.Append(gone.Count > 0 ? "Older" : "some mods are older").Append(" than in this save: ").Append(string.Join(", ", older.ToArray())).Append(". ");
            text.Append("Saving now can lose what they added. To keep it, leave without saving, ")
                .Append(gone.Count > 0 && older.Count > 0 ? "turn the mods on and update them" : gone.Count > 0 ? "turn the mods on" : "update the mods")
                .Append(", then restart the game.");
            return text.ToString();
        }

        public static List<string> LogLines(SaveRecord record, IEnumerable<SaveChange> changes, int day)
        {
            var lines = new List<string>();
            if (record == null)
            {
                lines.Add("Save check: this save has no record of its pack members yet; the next save adds one.");
                return lines;
            }
            string head = "Save check: last saved on day " + record.Day + " with HART. Mod Pack " + (record.PackVersion ?? "?");
            if (!record.Readable)
            {
                lines.Add(head + ", in a format this version can't read; the members weren't compared.");
                return lines;
            }
            var list = changes.ToList();
            lines.Add(head + (list.Count == 0 ? "; its " + record.Members.Count + " pack members are unchanged." : "."));
            if (record.Day != day) lines.Add("Save check: the save is on day " + day + ", so it was saved without HART. Mod Pack since then.");
            lines.AddRange(list.Select(Line));
            return lines;
        }

        static string Line(SaveChange change)
        {
            string name = "Save check: " + change.Now.Member.Title;
            switch (change.Kind)
            {
                case SaveChangeKind.Gone: return name + " " + Describe(change.Before.Version, change.Before.Build) + " ran at the last save and isn't running now.";
                case SaveChangeKind.StillGone: return name + " isn't running; the save has gone on without it since day " + change.Before.OffSince + ".";
                case SaveChangeKind.Back: return name + " runs again; the save went on without it from day " + change.Before.OffSince + ".";
                case SaveChangeKind.Older: return name + " " + Describe(change.Now.Version, change.Now.Build) + " is older than the save's " + Describe(change.Before.Version, change.Before.Build) + ".";
                default: return name + " changed since the last save: " + Describe(change.Before.Version, change.Before.Build) + " to " + Describe(change.Now.Version, change.Now.Build) + ".";
            }
        }

        static string Describe(string version, string build)
        {
            string shortBuild = build == null ? "unknown build" : "build " + (build.Length > 8 ? build.Substring(0, 8) : build);
            return version == null ? shortBuild : version + " (" + shortBuild + ")";
        }

        // Only when both versions are plain numbers and one is lower; a suffix such as "-beta" says nothing about order.
        public static bool IsOlder(string now, string before)
        {
            Version a = Numbers(now), b = Numbers(before);
            return a != null && b != null && a < b;
        }

        static Version Numbers(string text)
        {
            if (text == null) return null;
            int dash = text.IndexOf('-');
            Version version;
            if (!Version.TryParse(dash > 0 ? text.Substring(0, dash) : text, out version)) return null;
            // "1.2" and "1.2.0" are the same release.
            return new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
        }
    }
}
