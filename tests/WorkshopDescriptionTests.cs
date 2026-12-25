using System;
using System.IO;
using Xunit;

public class WorkshopDescriptionTests
{
    // Steam rejects a longer Workshop description with InvalidParam. The limit counts UTF-8 bytes, not characters.
    private const int SteamLimit = 8000;

    [Fact]
    public void The_description_fits_the_Steam_limit()
    {
        long size = new FileInfo(Path.Combine(AppContext.BaseDirectory, "workshop", "DESCRIPTION.bbcode.txt")).Length;
        Assert.True(size < SteamLimit, $"workshop/DESCRIPTION.bbcode.txt is {size} bytes; it must stay under {SteamLimit}");
    }
}
