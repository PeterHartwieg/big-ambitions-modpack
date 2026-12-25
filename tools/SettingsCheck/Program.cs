using System.Collections;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using HarmonyLib;

// The series settings against the real mods: every option id the button writes is a string in its owner's DLL, the
// button finds Dynamic Rivals', Rival Balance's and our own options on the pages those mods really register, and the
// custom game prefill resolves and applies on the game's own screen. No game launched, PlayerPrefs written or save read.
if (args.Length != 6)
{
    Console.Error.WriteLine("Usage: SettingsCheck <game Managed folder> <HARTModPack.dll> <RealLifeOverhaul.dll> <DynamicRivals.dll> <HARTRivalBalance.dll> <export-series-settings.ps1>");
    return 2;
}
string managed = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    if (new[] { "mscorlib", "System", "System.Core", "netstandard" }.Contains(name.Name)) return null;
    string path = Path.Combine(managed, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
};
const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL " + name);
    checks++; Console.WriteLine("PASS " + name);
}
var patch = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]));
var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(managed, "BigAmbitions.dll"));
var modApi = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(managed, "BigAmbitions.ModAPI.dll"));
var dr = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[3]));
var rb = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[4]));
Type P(string type) => patch.GetType("HardModePatch." + type, true)!;
var table = (Array)P("Core.SeriesSettings").GetField("Options")!.GetValue(null)!;
object F(object o, string f) => o.GetType().GetField(f)!.GetValue(o)!;
var rows = table.Cast<object>().Select(o => (Owner: (string)F(o, "Owner"), Id: (string)F(o, "Id"), Value: (int)F(o, "Value"), Kind: F(o, "Kind").ToString())).ToList();

// 1. Every id is a string literal in its owner's DLL (RLO's ids are constants, inlined where they are registered).
HashSet<string> Strings(string path)
{
    using var pe = new PEReader(File.OpenRead(path));
    var md = pe.GetMetadataReader();
    var all = new HashSet<string>();
    var handle = MetadataTokens.UserStringHandle(1);
    while (!handle.IsNil) { all.Add(md.GetUserString(handle)); handle = MetadataReaderExtensions.GetNextHandle(md, handle); }
    return all;
}
var owners = new Dictionary<string, string> { { "RealLifeOverhaul", args[2] }, { "DynamicRivals", args[3] }, { "HARTRivalBalance", args[4] } };
foreach (var owner in owners)
{
    var strings = Strings(Path.GetFullPath(owner.Value));
    var missing = rows.Where(r => r.Owner == owner.Key && !strings.Contains(r.Id)).Select(r => r.Id).ToList();
    Check(missing.Count == 0, owner.Key + ": all " + rows.Count(r => r.Owner == owner.Key) + " option ids are in its DLL" + (missing.Count > 0 ? " (missing " + string.Join(", ", missing) + ")" : ""));
}

// 2. The real option pages of Dynamic Rivals, Rival Balance and HMP, then what the button would write.
var service = modApi.GetType("BigAmbitions.Mods.OptionsService", true)!;
var entries = (IDictionary)service.GetField("Entries", Any)!.GetValue(null)!;
dr.GetType("DynamicRivals.DynamicRivalsMod", true)!.GetMethod("RegisterOptions", Any)!.Invoke(null, null);
rb.GetType("Hart.RivalBalance.PresetOptions", true)!.GetMethod("Register", Any)!.Invoke(null, new object[] { "C:/ModsLocal/HARTRivalBalance" });
var options = P("Options");
var pageType = modApi.GetType("BigAmbitions.Mods.ModOptions", true)!;
var ownPage = Activator.CreateInstance(pageType)!;
options.GetMethod("AppendTo", Any)!.Invoke(null, new[] { ownPage });
service.GetMethod("Register", Any)!.Invoke(null, new[] { (object)"3830000000", ownPage });
Check(entries.Contains("Dynamic Rivals") && entries.Contains("C:/ModsLocal/HARTRivalBalance") && entries.Contains("3830000000"), "the three mods register their real pages");
var preview = ((IEnumerable<string>)P("SeriesSettingsButton").GetMethod("Preview")!.Invoke(null, null)!).ToList();
foreach (var line in preview) Console.WriteLine("  " + line);
string Line(string owner, string id) => preview[rows.FindIndex(r => r.Owner == owner && r.Id == id)];
Check(Line("HARTRivalBalance", "rival_preset") == "HART. Thriving Rivals rival_preset -> m:C:/ModsLocal/HARTRivalBalance:rival_preset = 1", "Rival Balance: rival_preset found by owner and id, written to Normal");
foreach (var r in rows.Where(r => r.Owner == "DynamicRivals"))
    Check(Line(r.Owner, r.Id) == "Dynamic Rivals " + r.Id + " -> m:Dynamic Rivals:" + r.Id + " = " + r.Value, "Dynamic Rivals: " + r.Id + " = " + r.Value);
foreach (var r in rows.Where(r => r.Owner == "HARTModPack"))
    Check(Line(r.Owner, r.Id) == "HART. Mod Pack " + r.Id + " -> m:3830000000:" + r.Id + " = " + r.Value, "HMP: " + r.Id + " = " + r.Value);
Check(rows.Where(r => r.Owner == "RealLifeOverhaul").All(r => Line(r.Owner, r.Id).EndsWith("skipped, Real Life Overhaul isn't loaded or has no options")), "RLO not registered here: every RLO value is skipped and named, nothing guessed");

// 2b. Apply, compare and put back on those real pages, against an in-memory store instead of PlayerPrefs.
var page = entries["3830000000"]!;
var buttons = ((IEnumerable)page.GetType().GetProperty("Options")!.GetValue(page)!).Cast<object>().Count(o => o.GetType().Name == "ButtonOption");
Check(buttons == 3, "The pack's page has the apply, put back and compare buttons");
var captionFor = patch.GetType("HARTModPack.Core.ButtonCaptions", true)!.GetMethod("KeyFor")!;
var captionKeys = ((IEnumerable)page.GetType().GetProperty("Options")!.GetValue(page)!).Cast<object>().Where(o => o.GetType().Name == "ButtonOption")
    .Select(o => (string)captionFor.Invoke(null, new[] { o.GetType().GetProperty("Label")!.GetValue(o) })).ToList();
Check(captionKeys.All(k => k != null) && captionKeys.Distinct().Count() == 3, "each of the three buttons has its own caption");
var profile = P("Core.SeriesProfile");
var store = DispatchProxy.Create(P("Core.ISettingsStore"), typeof(MemoryStore));
var values = ((MemoryStore)store).Values;
var log = DispatchProxy.Create(P("Core.IProfileLog"), typeof(PrintLog));
var live = P("SeriesSettingsButton").GetMethod("Registered", Any)!.Invoke(null, null)!;
(int Changed, int Same, int Kept, int Skipped) Run(string method)
{
    object[] arguments = method == "Restore" ? new[] { live, store, log } : new[] { table, live, store, log };
    var result = profile.GetMethod(method)!.Invoke(null, arguments)!;
    return ((int)F(result, "Changed"), (int)F(result, "Same"), (int)F(result, "Kept"), ((ICollection)F(result, "Skipped")).Count);
}
int rloRows = rows.Count(r => r.Owner == "RealLifeOverhaul"), here = rows.Count - rloRows;
const string Wholesale = "m:Dynamic Rivals:wholesale_rival_count", Preset = "m:C:/ModsLocal/HARTRivalBalance:rival_preset", Rent = "m:3830000000:rent_rebalance";
values[Wholesale] = 3; values[Preset] = 2; values[Rent] = 1; values["m:someone:else"] = 9;
var original = new Dictionary<string, object>(values);
bool Same(Dictionary<string, object> a, Dictionary<string, object> b) => a.Count == b.Count && a.All(v => b.TryGetValue(v.Key, out var other) && Equals(other, v.Value));
var differs = Run("Compare");
Check(differs.Changed > 3 && differs.Changed + differs.Same == here && differs.Skipped == rloRows && Same(original, values), "compare: " + differs.Changed + " of " + here + " options here differ, RLO's " + rloRows + " are not found, nothing written");
Run("Apply");
Check((int)values[Wholesale] == 0 && (int)values[Preset] == 1 && (int)values[Rent] == 0 && Run("Compare").Same == here, "apply: every option registered here holds the series value");
var back = Run("Restore");
Check(back.Kept == 0 && back.Skipped == 0 && Same(original, values), "put back: the store is exactly as it was before the button, backup removed");

var rlo = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[2]));
if (rlo.GetType("RealLifeOverhaul.Careers.CourseDef", false) != null && Strings(Path.GetFullPath(args[2])).Contains("offence_red_light"))
{
    var offences = new[] { "offence_red_light", "offence_speeding", "offence_pavement", "offence_wrong_way", "offence_drink", "offence_jaywalk", "offence_cross_red", "offence_horn" };
    var rloIds = rows.Where(r => r.Owner == "RealLifeOverhaul" && r.Id != "player_offences").Select(r => (r.Id, r.Kind)).Concat(offences.Select(o => (o, "Toggle"))).ToList();
    Type[] rloTypes;
    try { rloTypes = rlo.GetTypes(); } catch (ReflectionTypeLoadException e) { rloTypes = e.Types.Where(t => t != null).ToArray()!; }
    var callback = rloTypes.SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
        .First(m => !m.IsGenericMethodDefinition && !m.DeclaringType!.ContainsGenericParameters && m.ReturnType == typeof(void) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(bool));
    var rloPage = Activator.CreateInstance(pageType)!;
    var toggle = pageType.GetMethod("AddToggle")!;
    var slider = pageType.GetMethod("AddSlider")!;
    toggle.Invoke(rloPage, new object[] { "rlo_owner_probe", "probe", true, callback.CreateDelegate(typeof(Action<bool>)) });
    foreach (var (id, kind) in rloIds)
        if (kind == "Toggle") toggle.Invoke(rloPage, new object[] { id, id, true, null });
        else slider.Invoke(rloPage, new object[] { id, id, 0, 100, 1, null, null });
    service.GetMethod("Register", Any)!.Invoke(null, new[] { (object)"RealLifeOverhaul", rloPage });
    var onRlo1 = ((IEnumerable<string>)P("SeriesSettingsButton").GetMethod("Preview")!.Invoke(null, null)!).ToList();
    foreach (var line in onRlo1) Console.WriteLine("  " + line);
    Check(offences.All(o => onRlo1.Contains("Real Life Overhaul " + o + " -> m:RealLifeOverhaul:" + o + " = 0")) && !onRlo1.Any(l => l.Contains("player_offences")),
        "RLO 1.0: the eight offence_* toggles are written to 0 instead of player_offences");
    Check(!onRlo1.Any(l => l.StartsWith("HART. Mod Pack factory_diplomas")) && onRlo1.Contains((string)P("Core.RloLine").GetField("SeriesDiplomasOff")!.GetRawConstantValue()!),
        "RLO 1.0: the button leaves factory_diplomas alone and says it is off on RLO 1.0");
    Check(!onRlo1.Any(l => l.Contains(": skipped,")), "RLO 1.0 with its option set: nothing skipped, so no 'some options weren't found' notice");
    // The buttons use RLO 1.0's own list of values, so a full set compares as a match there too.
    var fullLive = P("SeriesSettingsButton").GetMethod("Registered", Any)!.Invoke(null, null)!;
    var rlo1Wanted = P("SeriesSettingsButton").GetMethod("Wanted", Any)!;
    var logMute = new Harmony("settingscheck.log");
    object rlo1Table;
    logMute.Patch(patch.GetType("HARTModPack.Log", true)!.GetMethod("Info", Any)!, prefix: new HarmonyMethod(typeof(CaptionProbes), nameof(CaptionProbes.Skip)));
    try { rlo1Table = rlo1Wanted.Invoke(null, new[] { fullLive })!; }
    finally { logMute.UnpatchAll(logMute.Id); }
    object On1(string method) => profile.GetMethod(method)!.Invoke(null, method == "Restore" ? new[] { fullLive, store, log } : new[] { rlo1Table, fullLive, store, log })!;
    int wantedCount = ((ICollection)rlo1Table).Count;
    values["m:RealLifeOverhaul:offence_horn"] = 1;
    var beforeRlo1 = new Dictionary<string, object>(values);
    On1("Apply");
    Check((int)F(On1("Compare"), "Same") == wantedCount && (int)values["m:RealLifeOverhaul:offence_horn"] == 0 && !values.ContainsKey("m:3830000000:factory_diplomas"),
        "RLO 1.0: after apply all " + wantedCount + " values match, without factory_diplomas");
    Check((int)F(On1("Restore"), "Kept") == 0 && Same(beforeRlo1, values), "RLO 1.0: put back restores the store, the offence toggles included");
    Check(!onRlo1.Any(l => l.Contains("living_population") || l.Contains("ui_interface") || l.Contains("start_debt")), "RLO 1.0's new options are not written");
}
var drPage = entries["Dynamic Rivals"]!;
var drOptions = (IEnumerable)drPage.GetType().GetProperty("Options")!.GetValue(drPage)!;
var wholesale = drOptions.Cast<object>().First(o => (string)o.GetType().GetProperty("Id")!.GetValue(o)! == "wholesale_rival_count");
var choices = (string[])wholesale.GetType().GetProperty("ChoiceKeys")!.GetValue(wholesale)!;
var occupancy = drOptions.Cast<object>().First(o => (string)o.GetType().GetProperty("Id")!.GetValue(o)! == "retail_occupancy");
var frequency = drOptions.Cast<object>().First(o => (string)o.GetType().GetProperty("Id")!.GetValue(o)! == "event_frequency");
Check(choices[0] == "7" && choices[1] == "8" && ((string[])occupancy.GetType().GetProperty("ChoiceKeys")!.GetValue(occupancy)!)[0] == "Vanilla"
    && ((string[])frequency.GetType().GetProperty("ChoiceKeys")!.GetValue(frequency)!)[2] == "Balanced", "Dynamic Rivals' choice lists: index 0 is 7, 1 is 8, occupancy 0 Vanilla, frequency 2 Balanced");

// 3. Custom game prefill on the game's own screen type.
var prefill = P("CustomGamePrefill");
var hooks = (IList<MethodBase>)prefill.GetMethod("ResolveHooks")!.Invoke(null, null)!;
Check(hooks.Count == 3 && hooks.All(h => h != null), "CustomGameOptionsHandler.Start, SetPreset, every GameVariables field and CustomGamePanel.Start with its handler and start button resolve");
var harmony = new Harmony("settingscheck");
harmony.Patch(hooks[0], postfix: new HarmonyMethod(prefill.GetMethod("StartPostfix", Any)));
harmony.Patch(hooks[2], postfix: new HarmonyMethod(prefill.GetMethod("PanelStartPostfix", Any)));
Check(Harmony.GetPatchInfo(hooks[0])!.Postfixes.Count == 1 && Harmony.GetPatchInfo(hooks[2])!.Postfixes.Count == 1, "both Start postfixes apply, so either Start order ends on the series values");
harmony.UnpatchAll(harmony.Id);
var variables = game.GetType("GameVariables", true)!;
var current = Activator.CreateInstance(variables)!;
variables.GetField("startingAge")!.SetValue(current, 30);
var preset = prefill.GetMethod("SeriesPreset", Any)!.Invoke(null, new[] { current })!;
object V(string f) => variables.GetField(f)!.GetValue(preset)!;
Check(!ReferenceEquals(preset, current) && (int)V("daysPerYear") == 60 && (int)V("startingMoney") == 0 && (float)V("rivalsDifficultyMultiplier") == 1.5f
    && (int)V("startingAge") == 18 && (int)V("taxPercentage") == 51 && (float)V("marketPriceMultiplier") == 1.3f && (float)V("baseCustomerPromotionMultiplier") == 0.5f
    && (float)V("wholesaleUrgentFeeMultiplier") == 2f && (float)V("exportMultiplier") == 0.1f && (float)V("sellingMultiplier") == 0.5f && !(bool)V("tutorialEnabled"),
    "the series preset carries every series value onto a copy of the game's preset");
Check((int)variables.GetField("startingAge")!.GetValue(current)! == 30, "the game's own preset object is left unchanged");

// 4. The Windows export script lists exactly the button's values.
var script = File.ReadAllText(Path.GetFullPath(args[5]));
var listed = System.Text.RegularExpressions.Regex.Matches(script, "@\\{ Owner = '([^']+)'; Id = '([^']+)'; Value = (\\d+) \\}")
    .Select(m => (m.Groups[1].Value, m.Groups[2].Value, int.Parse(m.Groups[3].Value))).ToList();
Check(listed.SequenceEqual(rows.Select(r => (r.Owner, r.Id, r.Value))), "export-series-settings.ps1 lists the same " + rows.Count + " options and values as Core/SeriesSettings");
// The caption fix must target the actual game adapter and withdraw its own hook on unload.
var captions = patch.GetType("HARTModPack.OptionButtonCaptions", true)!;
var captionHook = (MethodBase)captions.GetMethod("ResolveHook", Any)!.Invoke(null, null)!;
Check(captionHook.DeclaringType!.FullName == "BigAmbitions.ModsInternal.ModOptionsButtonControl"
    && captionHook.GetParameters().Single().ParameterType.FullName == "BigAmbitions.Mods.ModOption", "native option button initializer resolves");
const string captionOwner = "hartmodpack.ui.buttoncaptions";
var foreignCaptionOwner = new Harmony("settingscheck.caption.foreign");
var warned = captions.GetField("warned", Any)!;
object CaptionCall(string name, params object[] values) => captions.GetMethod(name, Any)!.Invoke(null, values)!;
try
{
    // Suppress Unity's native logger only, retaining the real postfix and warning deduplication.
    foreignCaptionOwner.Patch(patch.GetType("HARTModPack.Log", true)!.GetMethod("Warn", Any)!,
        prefix: new HarmonyMethod(typeof(CaptionProbes), nameof(CaptionProbes.CaptureWarning)));
    foreignCaptionOwner.Patch(captionHook, postfix: new HarmonyMethod(typeof(CaptionProbes), nameof(CaptionProbes.Noop)));
    CaptionCall("Start");
    Check(Harmony.GetPatchInfo(captionHook)!.Postfixes.Count(p => p.owner == captionOwner) == 1,
        "one button caption postfix installs under its presentation owner alongside another owner");
    var buttonType = modApi.GetType("BigAmbitions.Mods.ButtonOption", true)!;
    var label = (string)patch.GetType("HARTModPack.Core.ButtonCaptions", true)!.GetField("ApplyLabelKey")!.GetRawConstantValue()!;
    var foreignButton = Activator.CreateInstance(buttonType, new object[] { label, (Action)(() => { }) })!;
    CaptionCall("AfterInitialize", null, foreignButton);
    Check(!(bool)warned.GetValue(null)!, "another assembly's identical option label returns before accessing the UI");
    var callback = (Action)P("SeriesSettingsButton").GetMethod("Apply", Any)!.CreateDelegate(typeof(Action));
    var unrelated = Activator.CreateInstance(buttonType, new object[] { "unrelated", callback })!;
    CaptionCall("AfterInitialize", null, unrelated);
    CaptionCall("AfterInitialize", null, null);
    Check(!(bool)warned.GetValue(null)!, "unrelated own labels and non-button options return before accessing the UI");
    var ownButton = Activator.CreateInstance(buttonType, new object[] { label, callback })!;
    CaptionCall("AfterInitialize", null, ownButton);
    Check((bool)warned.GetValue(null)!, "own callback and real label reach the caption path and warn for a null control");
    int warnings = CaptionProbes.Warnings.Count;
    CaptionCall("AfterInitialize", null, ownButton);
    CaptionCall("Warn", "a different caption failure");
    CaptionCall("Warn", "a different caption failure");
    Check(warnings == 1 && CaptionProbes.Warnings.Count == 2, "repeated failures log once each while a distinct failure is still logged");
    CaptionCall("Stop");
    Check(!(bool)warned.GetValue(null)!, "unload resets the warning latch");
    Check(Harmony.GetPatchInfo(captionHook)?.Owners.Contains(captionOwner) != true
        && Harmony.GetPatchInfo(captionHook)?.Owners.Contains(foreignCaptionOwner.Id) == true,
        "caption unload removes only its own owner");
}
finally { CaptionCall("Stop"); foreignCaptionOwner.UnpatchAll(foreignCaptionOwner.Id); }
Console.WriteLine($"ALL {checks} SETTINGS CHECKS PASSED (offline; RLO's live options page, the in-game buttons, PlayerPrefs and the custom game screen remain unverified)");
return 0;


// The pack's interfaces exist only in the loaded DLL, so they are implemented by proxy.
public class MemoryStore : DispatchProxy
{
    public readonly Dictionary<string, object> Values = new();
    protected override object Invoke(MethodInfo method, object[] args)
    {
        switch (method.Name)
        {
            case "Has": return Values.ContainsKey((string)args[0]);
            case "GetInt": return (int)Values[(string)args[0]];
            case "GetString": return Values.TryGetValue((string)args[0], out var text) ? text : "";
            case "SetInt": case "SetString": Values[(string)args[0]] = args[1]; return null;
            case "Delete": Values.Remove((string)args[0]); return null;
            case "Save": return null;
            default: throw new NotSupportedException(method.Name);
        }
    }
}

public class PrintLog : DispatchProxy
{
    protected override object Invoke(MethodInfo method, object[] args) { if (method.Name == "Error") Console.WriteLine("  " + method.Name + " " + args[0]); return null; }
}

static class CaptionProbes
{
    internal static readonly List<string> Warnings = new List<string>();
    public static bool CaptureWarning(string message) { Warnings.Add(message); return false; }
    public static bool Skip() { return false; }
    public static void Noop() { }
}
