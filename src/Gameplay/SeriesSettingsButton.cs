using System;
using System.Collections.Generic;
using System.Linq;
using BigAmbitions.Mods;
using HardModePatch.Core;
using UI.Notification;

namespace HardModePatch
{
    // The three series buttons on our options page: apply, put back, compare. Each runs only when pressed. They find the
    // registered options by their owner's assembly and id and read and write them the way the game's own option
    // controls do (an int in PlayerPrefs under "m:<modId>:<optionId>", toggles 0 or 1, then the option's OnValueChanged).
    // What gets written, backed up and logged is decided in Core/SeriesProfile. Writing works only at the main menu.
    public static class SeriesSettingsButton
    {
        public const string NoticeKey = "hardmode_series_applied", PartialKey = "hardmode_series_applied_partial", FailedKey = "hardmode_series_failed", MainMenuKey = "hardmode_series_main_menu";
        public const string RestoredKey = "hardmode_series_restored", RestoredPartialKey = "hardmode_series_restored_partial", NoBackupKey = "hardmode_series_no_backup",
            RestoreFailedKey = "hardmode_series_restore_failed", RestoreMainMenuKey = "hardmode_series_restore_main_menu";
        public const string MatchKey = "hardmode_series_match", DiffersKey = "hardmode_series_differs", CompareFailedKey = "hardmode_series_compare_failed";

        sealed class Prefs : ISettingsStore
        {
            public bool Has(string key) { return UnityEngine.PlayerPrefs.HasKey(key); }
            public int GetInt(string key) { return UnityEngine.PlayerPrefs.GetInt(key); }
            public void SetInt(string key, int value) { UnityEngine.PlayerPrefs.SetInt(key, value); }
            public string GetString(string key) { return UnityEngine.PlayerPrefs.GetString(key, ""); }
            public void SetString(string key, string value) { UnityEngine.PlayerPrefs.SetString(key, value); }
            public void Delete(string key) { UnityEngine.PlayerPrefs.DeleteKey(key); }
            public void Save() { UnityEngine.PlayerPrefs.Save(); }
        }

        sealed class PlayerLog : IProfileLog
        {
            public void Info(string message) { Log.Info(message); }
            public void Warn(string message) { Log.Warn(message); }
            public void Error(string message) { Log.Error(message); }
        }

        static string OwnerOf(Delegate callback)
        {
            if (callback == null || callback.Method == null || callback.Method.DeclaringType == null) return null;
            return callback.Method.DeclaringType.Assembly.GetName().Name;
        }

        static Delegate CallbackOf(ModOption option)
        {
            var toggle = option as ToggleOption;
            if (toggle != null) return toggle.OnValueChanged;
            var slider = option as SliderOption;
            if (slider != null) return slider.OnValueChanged;
            var dropdown = option as DropdownOption;
            return dropdown != null ? dropdown.OnValueChanged : null;
        }

        // Every persisted toggle, slider and dropdown the game has registered, with the assembly that registered it.
        // An option without a callback takes the owner of its page's other options.
        static List<LiveOption> Registered()
        {
            var found = new List<LiveOption>();
            foreach (var entry in OptionsService.RegisteredEntries)
            {
                var page = entry.Value;
                if (page == null || page.Options == null) continue;
                string pageOwner = page.Options.Select(o => OwnerOf(CallbackOf(o))).FirstOrDefault(o => o != null);
                foreach (var option in page.Options)
                {
                    if (option == null || string.IsNullOrEmpty(option.Id)) continue;
                    string owner = OwnerOf(CallbackOf(option)) ?? pageOwner;
                    FoundOption seen = null;
                    var slider = option as SliderOption;
                    var dropdown = option as DropdownOption;
                    if (option is ToggleOption) seen = new FoundOption(owner, entry.Key, option.Id, OptionKind.Toggle, 0, 1);
                    else if (slider != null) seen = new FoundOption(owner, entry.Key, option.Id, OptionKind.Slider, slider.Min, slider.Max);
                    else if (dropdown != null) seen = new FoundOption(owner, entry.Key, option.Id, OptionKind.Dropdown, 0, dropdown.ChoiceKeys.Length - 1);
                    if (seen == null) continue;
                    var current = option;
                    found.Add(new LiveOption(seen, Default(option), value => Invoke(current, value)));
                }
            }
            return found;
        }

        static int Default(ModOption option)
        {
            var toggle = option as ToggleOption;
            if (toggle != null) return toggle.DefaultValue ? 1 : 0;
            var slider = option as SliderOption;
            if (slider != null) return slider.DefaultValue;
            var dropdown = option as DropdownOption;
            return dropdown != null ? dropdown.DefaultIndex : 0;
        }

        static void Invoke(ModOption option, int value)
        {
            var toggle = option as ToggleOption;
            if (toggle != null) { if (toggle.OnValueChanged != null) toggle.OnValueChanged(value != 0); return; }
            var slider = option as SliderOption;
            if (slider != null) { if (slider.OnValueChanged != null) slider.OnValueChanged(value); return; }
            var dropdown = option as DropdownOption;
            if (dropdown != null && dropdown.OnValueChanged != null) dropdown.OnValueChanged(value);
        }

        // What the button would write, without writing: "label -> key = value" or "label: skipped, reason". Used by
        // the offline SettingsCheck against the mods' real option pages.
        public static IList<string> Preview()
        {
            var foundList = Registered().Select(r => r.Found).ToList();
            var lines = new List<string>();
            bool diplomasOff = DiplomasOff();
            if (diplomasOff) lines.Add(RloLine.SeriesDiplomasOff);
            foreach (var wanted in RloLine.SeriesOptions(foundList, diplomasOff))
            {
                string reason;
                var found = SeriesSettings.Pick(wanted, foundList, out reason);
                lines.Add(found == null ? wanted.Label + ": skipped, " + reason : wanted.Label + " -> " + SeriesSettings.PrefKey(found.ModId, found.Id) + " = " + wanted.Value);
            }
            return lines;
        }

        static bool DiplomasOff()
        {
            var rlo = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == SeriesSettings.Rlo);
            return RealLifeOverhaulPatch.OffOnRlo1 || RealLifeOverhaulPatch.IdsTakenBy(rlo);
        }

        // The series values for the loaded RLO: on 1.0.x without factory_diplomas and with its split offence toggles.
        static IList<SeriesOption> Wanted(List<LiveOption> registered)
        {
            bool diplomasOff = DiplomasOff();
            if (diplomasOff) Log.Info(RloLine.SeriesDiplomasOff);
            return RloLine.SeriesOptions(registered.Select(r => r.Found).ToList(), diplomasOff);
        }

        // The main menu is open: its controller is registered (the game's InstanceBehavior singleton, unregistered on
        // destroy). SaveGameManager.Current is no guide, since the game keeps the last save there after returning.
        static bool MainMenuOpen() { return MainMenuController.IsInitialized; }

        static bool AtMainMenu()
        {
            try { return MainMenuOpen(); }
            catch (Exception)
            {
                var save = SaveGameManager.Current;
                return save == null || save.BuildingRegistrations == null || save.BuildingRegistrations.Count == 0;
            }
        }

        public static void Apply() { Guarded(FailedKey, RunApply); }
        public static void Restore() { Guarded(RestoreFailedKey, RunRestore); }
        public static void Compare() { Guarded(CompareFailedKey, RunCompare); }

        static void Guarded(string failedKey, Action run)
        {
            if (!GameplayFeatures.Active) return;
            try { run(); }
            catch (Exception ex)
            {
                Log.Error("Series settings: stopped: " + ex);
                Notice(failedKey);
            }
        }

        // In a game the Mods page runs every option's callback with the stored value each time it is opened, and some
        // callbacks act on the loaded save at once (RLO's clothes rule is kept per save, HMP's rules start charging).
        // So the buttons write only at the main menu.
        static bool RefusedInGame(string noticeKey)
        {
            if (AtMainMenu()) return false;
            Log.Info("Series settings: not at the main menu; nothing written. Press the button at the main menu.");
            Notice(noticeKey);
            return true;
        }

        // No page is registered again after writing: that rebuilds every mod's controls and fires all their callbacks. An
        // open Mods page shows the new values once it is opened again.
        static void RunApply()
        {
            if (RefusedInGame(MainMenuKey)) return;
            var registered = Registered();
            var options = Wanted(registered);
            Log.Info("Series settings: applying " + options.Count + " values.");
            var result = SeriesProfile.Apply(options, registered, new Prefs(), new PlayerLog());
            Log.Info("Series settings: " + result.Changed + " changed, " + result.Same + " already set, " + result.Skipped.Count + " skipped"
                + Names(result.Skipped) + ". Restart the game to use them.");
            Notice(result.Skipped.Count > 0 ? PartialKey : NoticeKey);
        }

        static void RunRestore()
        {
            if (RefusedInGame(RestoreMainMenuKey)) return;
            var registered = Registered();
            Log.Info("Series settings: putting back the settings from before the button.");
            var result = SeriesProfile.Restore(registered, new Prefs(), new PlayerLog());
            if (result.Unreadable) { Notice(RestoreFailedKey); return; }
            Log.Info("Series settings: " + result.Changed + " put back, " + result.Same + " stored defaults cleared, " + result.Kept + " changed since and left alone, "
                + result.Skipped.Count + " failed" + Names(result.Skipped) + ". Restart the game to use them.");
            if (result.Total == 0) { Notice(NoBackupKey); return; }
            Notice(result.Skipped.Count > 0 ? RestoredPartialKey : RestoredKey, "count", result.Changed, "kept", result.Kept, "failed", result.Skipped.Count);
        }

        static void RunCompare()
        {
            var registered = Registered();
            var result = SeriesProfile.Compare(Wanted(registered), registered, new Prefs(), new PlayerLog());
            Log.Info("Series settings: compared; " + result.Same + " of " + result.Total + " match, " + result.Changed + " differ, " + result.Skipped.Count + " not found.");
            Notice(result.Same == result.Total ? MatchKey : DiffersKey, "same", result.Same, "total", result.Total, "different", result.Changed, "missing", result.Skipped.Count);
        }

        static string Names(List<string> labels) { return labels.Count > 0 ? " (" + string.Join(", ", labels.ToArray()) + ")" : ""; }

        // The game drops a notice while one with the same identifier is still shown, so the identifier carries the key
        // and the numbers: another button's result, or a new count, always shows.
        static void Notice(string key, params object[] data)
        {
            var values = new Dictionary<string, string>();
            for (int i = 0; i + 1 < data.Length; i += 2) values[(string)data[i]] = data[i + 1].ToString();
            string id = "Hmp_" + key + string.Concat(values.Values.Select(v => "_" + v).ToArray());
            try { Notifications.Show(NotificationType.Info, key, values.Count > 0 ? values : null, 15f, id, null, true, false); }
            catch (Exception ex) { Log.Error("Could not show the series settings notice: " + ex.Message); }
        }
    }
}
