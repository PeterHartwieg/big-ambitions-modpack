using System;
using System.Linq;
using HARTModPack.Core;
using Xunit;

public class StartedModsTests
{
    static LoadedCopy Copy(string id, string build = "a") => new() { ModId = id, AssemblyName = "Mod" + id, Build = build };

    static StartedMods TwoParts()
    {
        var mods = new StartedMods();
        mods.Discovered(Copy("1"), ModParts.Startup, false);
        mods.Discovered(Copy("1"), ModParts.City, true);
        return mods;
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void Every_part_must_have_started(bool startup, bool city, bool running)
    {
        string[] on = { "1" }, off = Array.Empty<string>();
        Assert.Equal(running, TwoParts().Running(startup ? on : off, city ? on : off).Any());
    }

    [Fact]
    public void A_part_the_mod_does_not_have_is_not_expected()
    {
        var mods = new StartedMods();
        mods.Discovered(Copy("1"), ModParts.Startup, false);
        mods.Discovered(Copy("2"), ModParts.City, false);
        mods.Discovered(Copy("3"), ModParts.None, false);
        Assert.Equal(new[] { "1", "2" }, mods.Running(new[] { "1" }, new[] { "2" }).Select(c => c.ModId));
    }

    [Fact]
    public void A_started_mod_that_was_never_listed_leaves_the_answer_open()
    {
        Assert.Null(TwoParts().Running(new[] { "1", "9" }, new[] { "1" }));
        Assert.Null(TwoParts().Running(new[] { "1" }, new[] { "1", "9" }));
    }

    [Fact]
    public void An_update_on_disk_counts_only_once_the_old_build_has_stopped()
    {
        var mods = TwoParts();
        mods.Discovered(Copy("1", "b"), ModParts.Startup, true);
        Assert.Equal("a", Assert.Single(mods.Running(new[] { "1" }, new[] { "1" })).Build);
        mods.Discovered(Copy("1", "b"), ModParts.Startup, false);
        Assert.Equal("b", Assert.Single(mods.Running(new[] { "1" }, Array.Empty<string>())).Build);
    }
}
