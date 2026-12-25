using System;
using System.Collections.Generic;
using System.Linq;

namespace HARTModPack.Core
{
    // A mod can register one class for the game's startup and another for the city, under one mod ID. The game starts
    // each on its own, so one can fail while the other runs.
    [Flags]
    public enum ModParts { None = 0, Startup = 1, City = 2 }

    // Tells which mods run in a loaded city. It remembers each mod's DLL and parts, because the game's list of
    // discovered mods is empty while it rescans.
    public sealed class StartedMods
    {
        sealed class Known { public LoadedCopy Copy; public ModParts Parts; }

        readonly Dictionary<string, Known> known = new Dictionary<string, Known>(StringComparer.OrdinalIgnoreCase);

        // One discovered part. active: some part of this mod runs, so a different build under its ID is only on disk.
        public void Discovered(LoadedCopy copy, ModParts part, bool active)
        {
            if (copy == null || string.IsNullOrEmpty(copy.ModId) || part == ModParts.None) return;
            Known before;
            if (!known.TryGetValue(copy.ModId, out before)) known[copy.ModId] = new Known { Copy = copy, Parts = part };
            else if (before.Copy.Build == copy.Build) before.Parts |= part;
            else if (!active) known[copy.ModId] = new Known { Copy = copy, Parts = part };
        }

        // The mods with every part started, or null when a started mod was never seen in the game's list.
        public List<LoadedCopy> Running(ICollection<string> startup, ICollection<string> city)
        {
            if (startup.Concat(city).Any(id => !known.ContainsKey(id))) return null;
            var inStartup = new HashSet<string>(startup, StringComparer.OrdinalIgnoreCase);
            var inCity = new HashSet<string>(city, StringComparer.OrdinalIgnoreCase);
            return known.Where(k => ((k.Value.Parts & ModParts.Startup) == 0 || inStartup.Contains(k.Key))
                    && ((k.Value.Parts & ModParts.City) == 0 || inCity.Contains(k.Key)))
                .Select(k => k.Value.Copy).ToList();
        }
    }
}
