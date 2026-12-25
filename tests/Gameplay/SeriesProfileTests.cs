using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using HardModePatch.Core;
using Xunit;

public class SeriesProfileTests
{
    sealed class Store : ISettingsStore
    {
        public readonly Dictionary<string, object> Values = new();
        public readonly HashSet<string> Broken = new();
        public Action<string>? OnWrite;
        public int Saves;
        public bool Has(string key) => Values.ContainsKey(key);
        public int GetInt(string key) => (int)Values[key];
        public void SetInt(string key, int value) { Fail(key); OnWrite?.Invoke(key); Values[key] = value; }
        public string GetString(string key) => Values.TryGetValue(key, out var v) ? (string)v : "";
        public void SetString(string key, string value) { Fail(key); Values[key] = value; }
        public void Delete(string key) { Fail(key); OnWrite?.Invoke(key); Values.Remove(key); }
        public void Save() => Saves++;
        void Fail(string key) { if (Broken.Contains(key)) throw new InvalidOperationException("disk full"); }
    }

    sealed class Lines : IProfileLog
    {
        public readonly List<string> All = new();
        public void Info(string m) => All.Add("I " + m);
        public void Warn(string m) => All.Add("W " + m);
        public void Error(string m) => All.Add("E " + m);
    }

    const string Crime = "m:C:/Mods Local/Ünï:crime", Flare = "m:42:flare", Jobs = "m:42:jobs";
    static readonly SeriesOption[] Wanted =
    {
        new SeriesOption("Rlo", "RLO", "crime", OptionKind.Slider, 1, "test"),
        new SeriesOption("Rlo", "RLO", "flare", OptionKind.Toggle, 0, "test"),
        new SeriesOption("Rlo", "RLO", "jobs", OptionKind.Toggle, 1, "test")
    };

    readonly Store store = new();
    readonly Lines log = new();
    readonly List<string> calls = new();
    readonly List<LiveOption> live;

    public SeriesProfileTests()
    {
        live = new List<LiveOption>
        {
            new LiveOption(new FoundOption("Rlo", "C:/Mods Local/Ünï", "crime", OptionKind.Slider, 1, 10), 2, v => calls.Add("crime=" + v)),
            new LiveOption(new FoundOption("Rlo", "42", "flare", OptionKind.Toggle, 0, 1), 1, v => calls.Add("flare=" + v)),
            new LiveOption(new FoundOption("Rlo", "42", "jobs", OptionKind.Toggle, 0, 1), 1, v => calls.Add("jobs=" + v))
        };
    }

    ProfileResult Apply(params SeriesOption[] wanted) => SeriesProfile.Apply(wanted.Length > 0 ? wanted : Wanted, live, store, log);
    ProfileResult Restore() => SeriesProfile.Restore(live, store, log);

    [Fact]
    public void ApplyThenRestoreIsARoundTrip()
    {
        store.Values[Crime] = 7;
        store.Values["m:other:mod"] = 5;
        var before = new Dictionary<string, object>(store.Values);

        var applied = Apply();
        Assert.Equal((2, 1, 0), (applied.Changed, applied.Same, applied.Skipped.Count));
        Assert.Equal(new[] { 1, 0, 1 }, new[] { store.GetInt(Crime), store.GetInt(Flare), store.GetInt(Jobs) });

        var restored = Restore();
        Assert.Equal((2, 1, 0, 0), (restored.Changed, restored.Same, restored.Kept, restored.Skipped.Count));
        // Settings that were never stored are unstored again, and the backup itself is gone.
        Assert.Equal(before, store.Values);
        Assert.Equal(new[] { "crime=1", "flare=0", "crime=7", "flare=1" }, calls);
        Assert.Equal(2, store.Saves);
        Assert.Equal(0, Restore().Total);
    }

    [Fact]
    public void TheBackupIsStoredBeforeAnySettingIsWritten()
    {
        store.OnWrite = key => Assert.True(store.Has(SeriesBackup.StoreKey), key);
        Assert.Empty(Apply().Skipped);
        store.Values.Clear();
        store.Broken.Add(SeriesBackup.StoreKey);
        Assert.Throws<InvalidOperationException>(() => Apply());
        Assert.Empty(store.Values);
    }

    [Fact]
    public void ApplyingTwiceKeepsTheFirstBackup()
    {
        store.Values[Crime] = 7;
        Apply();
        Assert.Equal(3, Apply().Same);
        // A later series value for the same setting still goes back to the player's own.
        Apply(new SeriesOption("Rlo", "RLO", "crime", OptionKind.Slider, 3, "test"));
        Assert.Equal(3, store.GetInt(Crime));
        Restore();
        Assert.Equal(new Dictionary<string, object> { { Crime, 7 } }, store.Values);
    }

    [Fact]
    public void AValueThePlayerChangedAfterApplyIsLeftAlone()
    {
        store.Values[Crime] = 7;
        Apply();
        store.Values[Crime] = 4;
        store.Values.Remove(Flare); // the game's "reset category"
        calls.Clear();
        var restored = Restore();
        Assert.Equal((0, 1, 2), (restored.Changed, restored.Same, restored.Kept));
        Assert.Equal(new Dictionary<string, object> { { Crime, 4 } }, store.Values);
        Assert.Empty(calls);
    }

    [Fact]
    public void ApplyingAgainBacksUpThePlayersNewerValue()
    {
        store.Values[Crime] = 7;
        Apply();
        store.Values[Crime] = 4;
        Apply();
        Restore();
        Assert.Equal(4, store.GetInt(Crime));
    }

    [Fact]
    public void AValueThePlayerSetToTheNewSeriesValueIsTheirs()
    {
        store.Values[Crime] = 7;
        Apply();
        store.Values[Crime] = 3;
        Apply(new SeriesOption("Rlo", "RLO", "crime", OptionKind.Slider, 3, "test"));
        Restore();
        Assert.Equal(3, store.GetInt(Crime));
    }

    [Fact]
    public void RestoreReachesAModThatIsNotLoaded()
    {
        store.Values[Crime] = 7;
        Apply();
        live.Clear();
        calls.Clear();
        Assert.Equal(3, Restore().Changed);
        Assert.Equal(new Dictionary<string, object> { { Crime, 7 } }, store.Values);
        Assert.Empty(calls);
    }

    [Fact]
    public void AValueTheModNoLongerTakesGoesBackToItsDefault()
    {
        store.Values[Crime] = 9;
        Apply();
        live[0] = new LiveOption(new FoundOption("Rlo", "C:/Mods Local/Ünï", "crime", OptionKind.Slider, 1, 5), 2, v => calls.Add("crime=" + v));
        Restore();
        Assert.False(store.Has(Crime));
        Assert.Contains("crime=2", calls);
    }

    [Fact]
    public void AFailedWriteIsNamedAndKeepsItsBackup()
    {
        store.Values[Crime] = 7;
        store.Broken.Add(Flare);
        Assert.Equal(new[] { "RLO flare" }, Apply().Skipped);
        Assert.Equal(new[] { Crime, Jobs }, SeriesBackup.Decode(store.GetString(SeriesBackup.StoreKey)).Select(e => e.Key));

        store.Broken.Clear();
        store.Broken.Add(Crime);
        var restored = Restore();
        Assert.Equal(new[] { Crime }, restored.Skipped);
        Assert.Equal(Crime, SeriesBackup.Decode(store.GetString(SeriesBackup.StoreKey)).Single().Key);
        store.Broken.Clear();
        Restore();
        Assert.Equal(new Dictionary<string, object> { { Crime, 7 } }, store.Values);
    }

    [Fact]
    public void AModCallbackThatThrowsDoesNotStopTheRestAndCanBePutBack()
    {
        live[0] = new LiveOption(live[0].Found, 2, v => throw new Exception("mod bug"));
        Assert.Equal(new[] { "RLO crime" }, Apply().Skipped);
        Assert.Equal(0, store.GetInt(Flare));
        Assert.Empty(Restore().Skipped);
        Assert.Empty(store.Values);
    }

    [Fact]
    public void CompareCountsAndWritesNothing()
    {
        live.RemoveAt(1);
        store.Values[Crime] = 7;
        var before = new Dictionary<string, object>(store.Values);
        var result = SeriesProfile.Compare(Wanted, live, store, log);
        Assert.Equal((1, 1, 1, 3), (result.Changed, result.Same, result.Skipped.Count, result.Total));
        Assert.Contains(log.All, l => l.Contains("RLO crime is 7, the series uses 1"));
        Assert.Equal(before, store.Values);
        Assert.Empty(calls);
        Assert.Equal(0, store.Saves);
    }

    [Theory]
    [InlineData("something else")]
    [InlineData("hmp-series-backup 2\n1 0 key")]
    [InlineData("hmp-series-backup 1\n1 x key")]
    [InlineData("hmp-series-backup 1\n1 0")]
    [InlineData("hmp-series-backup 1\n1 0 key\n- 1 key")]
    public void AnUnreadableBackupIsNeverRestored(string text)
    {
        Assert.Null(SeriesBackup.Decode(text));
        store.Values[SeriesBackup.StoreKey] = text;
        store.Values[Crime] = 1;
        Assert.True(Restore().Unreadable);
        Assert.Equal(text, store.GetString(SeriesBackup.StoreKey));
        Assert.Equal(1, store.GetInt(Crime));
        Apply();
        Assert.NotNull(SeriesBackup.Decode(store.GetString(SeriesBackup.StoreKey)));
        Assert.Contains(log.All, l => l.StartsWith("W ") && l.Contains("can't be read"));
    }

    [Fact]
    public void BackupKeysSurviveEncoding()
    {
        var entries = new[] { new SeriesBackupEntry("m:C:/a b\tc\n%20/é:x", null, 1), new SeriesBackupEntry("k", -3, 0) };
        var back = SeriesBackup.Decode(SeriesBackup.Encode(entries));
        Assert.Equal(entries.Select(e => (e.Key, e.Before, e.Written)), back.Select(e => (e.Key, e.Before, e.Written)));
        Assert.Empty(SeriesBackup.Decode(""));
    }

    // The notices fill these in; a renamed placeholder would show its raw name.
    [Theory]
    [InlineData("hardmode_series_restored", "count,kept")]
    [InlineData("hardmode_series_restored_partial", "count,failed,kept")]
    [InlineData("hardmode_series_match", "total")]
    [InlineData("hardmode_series_differs", "different,missing,same,total")]
    public void NoticePlaceholdersMatchTheButtons(string key, string names)
    {
        var locale = JsonSerializer.Deserialize<Dictionary<string, string>>(System.IO.File.ReadAllText("Locales/en.json"))!;
        Assert.Equal(names, string.Join(",", Regex.Matches(locale[key], @"\{(\w+)\}").Select(m => m.Groups[1].Value).OrderBy(n => n)));
    }
}
