using System;
using System.Collections.Generic;
using System.Linq;

namespace HardModePatch.Core
{
    // Where the game keeps mod settings: PlayerPrefs in the game, a dictionary in the tests.
    public interface ISettingsStore
    {
        bool Has(string key);
        int GetInt(string key);
        void SetInt(string key, int value);
        string GetString(string key);
        void SetString(string key, string value);
        void Delete(string key);
        void Save();
    }

    public interface IProfileLog
    {
        void Info(string message);
        void Warn(string message);
        void Error(string message);
    }

    // A registered option with its mod's default and its callback.
    public sealed class LiveOption
    {
        public readonly FoundOption Found;
        public readonly int Default;
        public readonly Action<int> Changed;
        public LiveOption(FoundOption found, int defaultValue, Action<int> changed) { Found = found; Default = defaultValue; Changed = changed; }
        public string Key { get { return SeriesSettings.PrefKey(Found.ModId, Found.Id); } }
    }

    public sealed class ProfileResult
    {
        // Apply: values changed / already set. Restore: values put back / stored defaults cleared.
        // Compare: values that differ / that match.
        public int Changed, Same;
        // Apply and Compare: options not found or failed. Restore: values that couldn't be put back.
        public readonly List<string> Skipped = new List<string>();
        // Restore: settings the player changed after the button; left alone.
        public int Kept;
        // Restore: a backup exists but this version can't read it.
        public bool Unreadable;
        public int Total { get { return Changed + Same + Skipped.Count + Kept; } }
    }

    // Applying the series settings, putting the earlier ones back, and comparing. No game types: the button supplies the
    // registered options, PlayerPrefs and Player.log.
    public static class SeriesProfile
    {
        sealed class Step
        {
            public SeriesOption Wanted;
            public LiveOption Live;
            public int? Stored;
            public SeriesBackupEntry Prior;
        }

        // Writes every series value that isn't stored yet. What each key held before goes into the backup first, so a
        // stop halfway leaves nothing overwritten without a record. Pressing it again keeps the first backup of a value
        // the player hasn't touched since, and backs up the player's newer value where they have.
        public static ProfileResult Apply(IEnumerable<SeriesOption> wanted, IList<LiveOption> registered, ISettingsStore store, IProfileLog log)
        {
            var result = new ProfileResult();
            string raw = store.GetString(SeriesBackup.StoreKey);
            var backup = SeriesBackup.Decode(raw);
            if (backup == null)
            {
                log.Warn("Series settings: the backup of your earlier settings can't be read and is replaced. It held: " + raw.Replace("\n", " | "));
                backup = new List<SeriesBackupEntry>();
            }
            var steps = new List<Step>();
            var found = registered.Select(r => r.Found).ToList();
            foreach (var option in wanted)
            {
                string reason;
                var pick = SeriesSettings.Pick(option, found, out reason);
                if (pick == null)
                {
                    result.Skipped.Add(option.Label);
                    log.Warn("Series settings: skipped " + option.Label + ": " + reason + ".");
                    continue;
                }
                var live = registered.First(r => ReferenceEquals(r.Found, pick));
                string key = live.Key;
                int? stored = Stored(store, key);
                var prior = backup.FirstOrDefault(e => e.Key == key);
                bool untouched = prior != null && stored == prior.Written;
                if (stored == option.Value)
                {
                    // The player set the series value themselves after changing ours: nothing of ours to undo.
                    if (!untouched) backup.Remove(prior);
                    result.Same++;
                    log.Info("Series settings: " + option.Label + " already " + option.Value + ".");
                    continue;
                }
                backup.Remove(prior);
                backup.Add(new SeriesBackupEntry(key, untouched ? prior.Before : stored, option.Value));
                steps.Add(new Step { Wanted = option, Live = live, Stored = stored, Prior = prior });
            }
            StoreBackup(store, backup);
            bool failed = false;
            foreach (var step in steps)
            {
                string label = step.Wanted.Label, key = step.Live.Key;
                int value = step.Wanted.Value, before = step.Stored ?? step.Live.Default;
                try { store.SetInt(key, value); }
                catch (Exception ex)
                {
                    result.Skipped.Add(label);
                    log.Error("Series settings: " + label + " could not be written to " + key + ": " + ex.Message);
                    backup.RemoveAll(e => e.Key == key);
                    if (step.Prior != null) backup.Add(step.Prior);
                    failed = true;
                    continue;
                }
                if (before == value)
                {
                    // Stored even when it is the mod's default, so a later default change doesn't move it.
                    result.Same++;
                    log.Info("Series settings: " + label + " already " + value + " (the default, now stored).");
                    continue;
                }
                try
                {
                    if (step.Live.Changed != null) step.Live.Changed(value);
                    result.Changed++;
                    log.Info("Series settings: " + label + " " + before + " -> " + value + " (" + step.Wanted.Why + ").");
                }
                catch (Exception ex)
                {
                    result.Skipped.Add(label);
                    log.Error("Series settings: " + label + " failed after writing " + key + ": " + ex.Message);
                }
            }
            if (failed) StoreBackup(store, backup);
            Save(store, log);
            return result;
        }

        // Puts back what each key held before the button. A setting that no longer holds the button's value was changed
        // by the player since and stays. Mods that aren't loaded get their stored value back too, without a callback.
        public static ProfileResult Restore(IList<LiveOption> registered, ISettingsStore store, IProfileLog log)
        {
            var result = new ProfileResult();
            var backup = SeriesBackup.Decode(store.GetString(SeriesBackup.StoreKey));
            if (backup == null)
            {
                result.Unreadable = true;
                log.Error("Series settings: the backup of your earlier settings can't be read; nothing written.");
                return result;
            }
            var left = new List<SeriesBackupEntry>();
            foreach (var entry in backup)
            {
                try
                {
                    int? stored = Stored(store, entry.Key);
                    if (stored != entry.Written)
                    {
                        result.Kept++;
                        log.Info("Series settings: " + entry.Key + " was changed after the button (" + Show(stored) + "); left alone.");
                        continue;
                    }
                    var live = registered.FirstOrDefault(r => r.Key == entry.Key);
                    int? before = entry.Before;
                    if (before.HasValue && live != null && (before < live.Found.Min || before > live.Found.Max))
                    {
                        log.Warn("Series settings: " + entry.Key + " no longer takes " + before + "; it goes back to the mod's default.");
                        before = null;
                    }
                    if (before.HasValue) store.SetInt(entry.Key, before.Value); else store.Delete(entry.Key);
                    log.Info("Series settings: " + entry.Key + " " + entry.Written + " -> " + Show(before) + (live == null ? " (its mod isn't loaded)." : "."));
                    int? now = before ?? (live != null ? live.Default : (int?)null);
                    if (now == entry.Written) { result.Same++; continue; }
                    result.Changed++;
                    if (live == null || live.Changed == null) continue;
                    try { live.Changed(now.Value); }
                    catch (Exception ex) { log.Error("Series settings: " + entry.Key + " is put back, but its mod reported an error; it is read again after a restart: " + ex.Message); }
                }
                catch (Exception ex)
                {
                    left.Add(entry);
                    result.Skipped.Add(entry.Key);
                    log.Error("Series settings: " + entry.Key + " could not be put back and stays in the backup: " + ex.Message);
                }
            }
            StoreBackup(store, left);
            Save(store, log);
            return result;
        }

        // Which settings differ from the series, without writing anything.
        public static ProfileResult Compare(IEnumerable<SeriesOption> wanted, IList<LiveOption> registered, ISettingsStore store, IProfileLog log)
        {
            var result = new ProfileResult();
            var found = registered.Select(r => r.Found).ToList();
            foreach (var option in wanted)
            {
                string reason;
                var pick = SeriesSettings.Pick(option, found, out reason);
                if (pick == null)
                {
                    result.Skipped.Add(option.Label);
                    log.Info("Series settings: can't compare " + option.Label + ": " + reason + ".");
                    continue;
                }
                var live = registered.First(r => ReferenceEquals(r.Found, pick));
                int? stored = Stored(store, live.Key);
                int current = stored ?? live.Default;
                if (current == option.Value) { result.Same++; continue; }
                result.Changed++;
                log.Info("Series settings: " + option.Label + " is " + current + (stored.HasValue ? "" : " (the default)") + ", the series uses " + option.Value + " (" + option.Why + ").");
            }
            return result;
        }

        static int? Stored(ISettingsStore store, string key) { return store.Has(key) ? store.GetInt(key) : (int?)null; }
        static string Show(int? value) { return value.HasValue ? value.Value.ToString() : "nothing stored, the mod's default"; }

        static void StoreBackup(ISettingsStore store, List<SeriesBackupEntry> backup)
        {
            if (backup.Count > 0) store.SetString(SeriesBackup.StoreKey, SeriesBackup.Encode(backup));
            else if (store.Has(SeriesBackup.StoreKey)) store.Delete(SeriesBackup.StoreKey);
        }

        static void Save(ISettingsStore store, IProfileLog log)
        {
            try { store.Save(); }
            catch (Exception ex) { log.Error("Series settings: PlayerPrefs.Save failed; the values hold until the game quits normally: " + ex.Message); }
        }
    }
}
