using System.Collections.Generic;
using System.Text;

namespace HARTModPack.Core
{
    // The status lines on the Mods page change at runtime, but the page shows localisation keys only.
    // The mod writes the current lines as a small locale table and registers it with the game.
    public static class LocaleFile
    {
        public const string KeyPrefix = "hartmodpack_status_";
        public const string SeriesKeyPrefix = "hartmodpack_series_";

        public static string Key(int index) { return KeyPrefix + index; }

        public static string SeriesKey(int index) { return SeriesKeyPrefix + index; }

        public static string Build(IList<string> lines, IList<string> seriesLines = null)
        {
            var rows = new List<string>();
            for (int i = 0; i < lines.Count; i++) rows.Add(Row(Key(i), lines[i]));
            if (seriesLines != null) for (int i = 0; i < seriesLines.Count; i++) rows.Add(Row(SeriesKey(i), seriesLines[i]));
            return "{\n" + string.Join(",\n", rows.ToArray()) + "\n}\n";
        }

        static string Row(string key, string text) { return "  \"" + key + "\": \"" + Escape(text) + "\""; }

        public static string Escape(string text)
        {
            var sb = new StringBuilder();
            foreach (char c in text ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
