using System;

namespace HARTModPack.Core
{
    // The game's header rows on the Mods page have a fixed height for one line of text, and the page doesn't resize them.
    public static class RowLayout
    {
        // How much taller than the game's own row one must be so its wrapped text stays inside. Zero for text on one line,
        // so short headers keep the game's look. Both heights come from the same text: unwrapped, and wrapped to the row's width.
        public static float ExtraHeight(float oneLine, float wrapped)
        {
            float extra = wrapped - oneLine;
            if (float.IsNaN(extra) || float.IsInfinity(extra)) return 0f;
            return Math.Max(0f, extra);
        }
    }
}
