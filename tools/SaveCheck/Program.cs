using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using HarmonyLib;

// Runs the built pack's save check against the game's own event, save and mod-list classes, without the game:
// record on save, compare on load, the game's event resets, a rescan in the middle of a save, and unload.
if (args.Length != 2) throw new ArgumentException("SaveCheck <game Managed folder> <HARTModPack.dll>");
const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
const string Key = "hartmodpack:members";
string managed = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (ctx, name) =>
{
    if (new[] { "mscorlib", "System", "System.Core", "netstandard" }.Contains(name.Name)) return null;
    string file = Path.Combine(managed, name.Name + ".dll");
    return File.Exists(file) ? ctx.LoadFromAssemblyPath(file) : null;
};
Assembly Load(string p) => AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(p));
var pack = Load(args[1]); var game = Load(Path.Combine(managed, "BigAmbitions.dll"));
var mods = Load(Path.Combine(managed, "BigAmbitions.ModsInternal.dll")); var api = Load(Path.Combine(managed, "BigAmbitions.ModAPI.dll"));
int count = 0;
void Check(bool ok, string label) { if (!ok) throw new Exception("FAIL " + label); Console.WriteLine("PASS " + label); count++; }
object Call(Type t, string name, params object[] values) => t.GetMethod(name, Any).Invoke(null, values);

// Only the engine is stubbed: the Unity host object, logging and the notice coroutine.
var harmony = new Harmony("savecheck.engine");
HarmonyMethod Stub(string name) => new HarmonyMethod(typeof(Stubs).GetMethod(name));
var lifecycle = api.GetType("BAModAPI.Services.UnityLifecycleProvider", true);
harmony.Patch(lifecycle.GetMethod("EnsureInstance", Any), prefix: Stub(nameof(Stubs.Skip)));
foreach (string level in new[] { "Info", "Warn", "Error" }) harmony.Patch(pack.GetType("HARTModPack.Log", true).GetMethod(level, Any), prefix: Stub(nameof(Stubs.Logged)));
harmony.Patch(pack.GetType("HARTModPack.PackRunner", true).GetMethod("NotifyPlayer", Any), prefix: Stub(nameof(Stubs.Noticed)));

var watcher = pack.GetType("HARTModPack.SaveMembers", true);
var events = game.GetType("GlobalEvents", true); var onSave = events.GetField("onSaveGame", Any);
var current = game.GetType("SaveGameManager", true).GetField("_current", Any);
var registry = mods.GetType("BigAmbitions.ModsInternal.ModDiscoveryRegistry", true);
var entryType = mods.GetType("BigAmbitions.ModsInternal.DiscoveredModEntry", true);
var entries = (IDictionary)registry.GetField("EntriesByScope", Any).GetValue(null);
var active = (IDictionary)mods.GetType("BigAmbitions.ModsInternal.ModLifecycleLoader", true).GetField("ActiveModIdsByScope", Any).GetValue(null);
var scopeType = entries.GetType().GetGenericArguments()[0];
object init = Enum.Parse(scopeType, "Initialization"), city = Enum.Parse(scopeType, "City");

Type Mod(string name, string version)
{
    var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name) { Version = Version.Parse(version) }, AssemblyBuilderAccess.Run);
    return assembly.DefineDynamicModule(name).DefineType("Entry").CreateType();
}
void Discover(object scope, string id, Type type)
{
    if (!entries.Contains(scope)) entries[scope] = Activator.CreateInstance(typeof(List<>).MakeGenericType(entryType));
    var entry = Activator.CreateInstance(entryType);
    entryType.GetProperty("ModId").SetValue(entry, id); entryType.GetProperty("EntryType").SetValue(entry, type);
    ((IList)entries[scope]).Add(entry);
}
void Started(object scope, params string[] ids) => active[scope] = new HashSet<string>(ids);
object NewGame(Dictionary<string, string> data, int day, bool withCity = true)
{
    var type = game.GetType("GameInstance", true); var value = RuntimeHelpers.GetUninitializedObject(type);
    type.GetField("modData", Any).SetValue(value, data); type.GetField("Day", Any).SetValue(value, day);
    var buildings = type.GetField("BuildingRegistrations", Any); var list = (IList)Activator.CreateInstance(buildings.FieldType);
    if (withCity) list.Add(RuntimeHelpers.GetUninitializedObject(game.GetType("BuildingRegistration", true)));
    buildings.SetValue(value, list);
    return value;
}
void Tick() => Call(watcher, "Watch");
// The game's own order: clear the events, set the save, run frames while the city loads, then report it loaded.
void LoadSave(object save)
{
    Stubs.Log.Clear(); Stubs.Notices.Clear();
    Call(events, "Init"); current.SetValue(null, save); Tick(); Tick();
    Check(Stubs.Log.Count == 0 && Stubs.Notices.Count == 0, "nothing is compared before the save has finished loading");
    Call(events, "InvokeOnGameLoaded"); Tick();
}
void Save() => ((Action)onSave.GetValue(null))();
bool Logged(string text) => Stubs.Log.Any(l => l.Contains(text));

Type rlo = Mod("RealLifeOverhaul", "1.0.6.0"), trucks = Mod("FoodTrucks", "0.0.0.0"), camera = Mod("CameraTools", "0.0.0.0"), seasons = Mod("AlcwareSeasons", "0.0.0.0"), other = Mod("Unrelated", "3.0.0.0");
Discover(init, "1", rlo); Discover(init, "4", other); Discover(city, "2", trucks); Discover(city, "3", camera);
Started(init, "1", "4"); Started(city, "2", "3");
Call(watcher, "Start"); Call(watcher, "Start");

var data = new Dictionary<string, string> { { "unrelated:record", "unchanged" } };
LoadSave(NewGame(data, 5));
Check(Stubs.Notices.Count == 0 && Logged("no record") && !data.ContainsKey(Key), "a save without a record loads silently and unchanged");
Check(((Action)onSave.GetValue(null)).GetInvocationList().Length == 1, "one save subscription across duplicate starts and an event reset");
Save();
string full = data[Key];
Check(full.Contains("RealLifeOverhaul|1.0.6|") && full.Contains("FoodTrucks||") && !full.Contains("Unrelated") && data["unrelated:record"] == "unchanged", "saving records the running members under the pack's own key only");

LoadSave(NewGame(data, 5));
Check(Stubs.Notices.Count == 0 && Logged("unchanged"), "the same members load without a notice");

entries.Clear(); Save();
Check(data[Key] == full, "a save during the game's rescan still records the running members");
Discover(init, "1", rlo); Discover(init, "4", other); Discover(city, "2", trucks); Discover(city, "3", camera);

// Discovered but not started: the game's own load prompt doesn't notice this one.
Started(city, "3");
LoadSave(NewGame(data, 5));
Check(Stubs.Notices.Count == 1 && Stubs.Notices[0].Contains("HART. Street Food") && !Stubs.Notices[0].Contains("Real Life"), "a member that failed to start is named in one notice");
Check(data[Key] == full, "loading never writes the record");
Tick(); Tick();
Check(Stubs.Notices.Count == 1, "one check per load");
Save();
LoadSave(NewGame(data, 6));
Check(Stubs.Notices.Count == 0 && Logged("without it since day 5"), "a save that went on without the member stays quiet and logs since when");

// One mod ID with a startup, a main-menu and a city class, as Alcware - Seasons has: the city class holds the gameplay.
object menu = Enum.Parse(scopeType, "MainMenu");
Discover(init, "5", seasons); Discover(menu, "5", seasons); Discover(city, "5", seasons);
Started(init, "1", "4", "5"); Started(city, "2", "3", "5");
var parts = new Dictionary<string, string>();
LoadSave(NewGame(parts, 7)); Save();
string whole = parts[Key];
Check(whole.Contains("AlcwareSeasons||") && whole.EndsWith("|0"), "a member whose main-menu class has stopped counts as running");
Started(city, "2", "3");
LoadSave(NewGame(parts, 7));
Check(Stubs.Notices.Count == 1 && Stubs.Notices[0].Contains("now: Alcware - Seasons."), "a member whose city class alone failed is named");
Save();
Check(parts[Key].Split('\n').Single(l => l.StartsWith("AlcwareSeasons|")).EndsWith("|7"), "saving records it as off since that day");
// The load starts during a rescan: the game skips the city classes and lists no mods.
entries.Clear(); active.Remove(city);
var rescan = new Dictionary<string, string> { { Key, whole } };
LoadSave(NewGame(rescan, 7));
Check(Stubs.Notices.Count == 1 && Stubs.Notices[0].Contains("Alcware - Seasons") && Stubs.Notices[0].Contains("HART. Street Food") && !Stubs.Notices[0].Contains("Real Life"), "city classes skipped by a rescan are reported from memory");

// An older build of a versioned member, as after a Steam rollback and a restart.
Call(watcher, "Stop"); Started(init); Started(city);
entries.Clear(); Discover(init, "1", Mod("RealLifeOverhaul", "1.0.5.0")); Call(watcher, "Start"); Started(init, "1");
LoadSave(NewGame(new Dictionary<string, string> { { Key, full } }, 5));
Check(Stubs.Notices.Count == 1 && Stubs.Notices[0].Contains("1.0.5 (the save has 1.0.6)") && Stubs.Notices[0].Contains("Street Food"), "an older member and a missing one share a notice");

entries.Clear(); Started(init, "1", "9");
var unknown = new Dictionary<string, string> { { Key, full } };
LoadSave(NewGame(unknown, 5)); Save();
Check(Stubs.Notices.Count == 0 && Logged("rescanning") && unknown[Key] == full, "unidentified running mods neither warn nor overwrite the record");

LoadSave(NewGame(new Dictionary<string, string> { { Key, full } }, 1, withCity: false));
Check(Stubs.Notices.Count == 0 && Stubs.Log.Count == 0, "character creation is not a loaded save");

Started(init); var bare = NewGame(null, 2); LoadSave(bare); Save();
Check(((Dictionary<string, string>)bare.GetType().GetField("modData", Any).GetValue(bare))[Key].StartsWith("1|"), "a save without mod data gets the record");

var kept = new Dictionary<string, string> { { Key, full } };
current.SetValue(null, NewGame(kept, 5)); Call(events, "Init"); Tick(); Call(watcher, "Stop"); Stubs.Log.Clear(); Stubs.Notices.Clear();
Call(events, "InvokeOnGameLoaded");
Check(onSave.GetValue(null) == null && kept[Key] == full && Stubs.Notices.Count == 0 && Stubs.Log.Count == 0, "unload detaches both subscriptions and leaves the record in the save");
Console.WriteLine($"ALL {count} SAVE CHECKS PASSED (offline)");

public static class Stubs
{
    public static readonly List<string> Log = new(), Notices = new();
    public static bool Skip() => false;
    public static bool Logged(string message) { Log.Add(message); return false; }
    public static bool Noticed(string text) { Notices.Add(text); return false; }
}
