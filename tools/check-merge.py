#!/usr/bin/env python3
"""Verify the 0.5.0 and 0.6.0 imports, release membership, locale, BBCode and packaged file hashes."""
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import zipfile

root = Path(__file__).resolve().parent.parent
legacy = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else root.parent / 'big-ambitions-hard-mode-patch'
commit = '36e8eec'
# This adapter needs lifecycle integration; its exact changes are reviewed separately.
adapters = {'src/HappinessRebalance.cs'}
# Explicit 1.1.0 follow-up deltas; preserve the rest of each imported implementation byte for byte.
reviewed_updates = {
    'Core/Targets.cs': [('"2f360a365cf7915f", "4f82b4f88f919178"', '"2f360a365cf7915f", "4f82b4f88f919178", "f339319c9ec1ad65", "1f7647f2e188a43e", "0c4b4aea5c339f91"'),
        ('"PolyModsHyperreal", "7d1bd589947558e2"', '"PolyModsHyperreal", "7d1bd589947558e2", "4ed645516d8ed091"'),
        ('        Refused\n    }', '        Refused,\n        OffOnRlo1\n    }')],
    # RLO 1.0 uses the diploma ids for its own courses and adds a by-phone closure key (docs/rlo-compatibility.md, review of 1.0.5).
    'Core/FactoryDiplomas.cs': [('        public static bool GateReady(',
        "        // RLO's own catalogue, before HMP adds anything, already has a course under one of HMP's ids. RLO 1.0 uses\n"
        "        // 18, 19 and 34 for its building trades, so records under those ids are RLO's own and never HMP's.\n"
        '        public static bool IdsTaken(IEnumerable<int> rloIds)\n'
        '        {\n'
        '            foreach (var id in rloIds) if (ForId(id) != null) return true;\n'
        '            return false;\n'
        '        }\n\n'
        '        public static bool GateReady(')],
    'Core/UtilityClosureReason.cs': [('                case "reallife_util_closed_apply": return "hardmode_closed_apply";\n',
        '                case "reallife_util_closed_apply": return "hardmode_closed_apply";\n'
        "                // RLO 1.0's wording while there is no utilities office to visit: apply in the Utilities app.\n"
        '                case "reallife_util_closed_apply_app": return "hardmode_closed_apply";\n')],
    'Core/Rules.cs': [
        ('public static readonly Rule UtilityClosureReasons = new Rule("utility_closure_reasons", null, true);',
         'public static readonly Rule UtilityClosureReasons = new Rule("utility_closure_reasons", null, true);\n        public static readonly Rule MuteRloNightChirping = new Rule("mute_rlo_night_chirping", null, true);'),
        ('OfficeIt, UtilityClosureReasons, FactoryDiplomas', 'OfficeIt, UtilityClosureReasons, MuteRloNightChirping, FactoryDiplomas')],
    'Core/SeriesSettings.cs': [('Hmp("office_it", "Economy Expansion running costs on RLO"),',
        'Hmp("office_it", "Economy Expansion running costs on RLO"),\n            Hmp("mute_rlo_night_chirping", "mute only RLO city crickets"),')],
    'src/RloGate.cs': [
        ('owner job pay and the hotel rule can run.', 'owner job pay, utility closure reasons, night chirping mute and the hotel rule can run.'),
        ('+ " and the hotel', '+ ", utility closure reasons, night chirping mute and the hotel'),
        ('|| Rules.OwnerJobFullPay.Enabled || Rules.HappinessRebalance.Enabled;', '|| Rules.OwnerJobFullPay.Enabled || Rules.HappinessRebalance.Enabled || Rules.MuteRloNightChirping.Enabled;')],
    # Hyperreal 1.1.4 (docs/hyperreal-map-return.md, review of 1.1.4): a second reviewed build with its own Apply and Ensure bodies.
    'src/HyperrealPatch.cs': [
        ('        static readonly MapReturn mapReturn',
         '        // The reviewed EnhancementVolume bodies of each build in Targets.Hyperreal.VerifiedHashes, in that order: 1.1.2, 1.1.4.\n'
         '        static readonly string[] ApplyBodies = { "b3c3d17b93a11bc1", "7f32915fb324aeb0" };\n'
         '        static readonly string[] EnsureBodies = { "095bef24db378bf1", "aa702c53dccc8d9f" };\n'
         '        static readonly MapReturn mapReturn'),
        ('BinaryCompatibility.Reviewed(target, Targets.Hyperreal.VerifiedHashes[0])', 'ReviewedBuild(target) >= 0'),
        ('            return new[] {\n                new ContractCheck(hooks[0]',
         '            int build = Math.Max(0, ReviewedBuild(target));\n            return new[] {\n                new ContractCheck(hooks[0]'),
        ('"Hyperreal EnhancementVolume.Apply", "b3c3d17b93a11bc1"', '"Hyperreal EnhancementVolume.Apply", ApplyBodies[build]'),
        ('"Hyperreal EnhancementVolume.Ensure", "095bef24db378bf1"', '"Hyperreal EnhancementVolume.Ensure", EnsureBodies[build]'),
        ('        static FieldInfo CheckedField(',
         '        static int ReviewedBuild(Assembly target)\n        {\n'
         '            return Array.FindIndex(Targets.Hyperreal.VerifiedHashes, hash => BinaryCompatibility.Reviewed(target, hash));\n'
         '        }\n\n'
         '        static FieldInfo CheckedField(')],
    'src/UtilityClosureReasonPatch.cs': [
        ('if (!TargetGate.Reviewed(Patcher.HashOf(a), new[] { "4f82b4f88f919178" }))', 'if (!RloLine.Accepts(Patcher.HashOf(a), new[] { "4f82b4f88f919178", "f339319c9ec1ad65", "1f7647f2e188a43e", "0c4b4aea5c339f91" }, a.GetName().Version))'),
        ('reviewed for RLO 0.49.0 only', 'reviewed for RLO 0.49.0, 0.50.0 and 1.0.x')],
}
# HMP 0.6.0 (PR big-ambitions-hard-mode-patch#3): the put-back and compare buttons. These files come from this commit instead.
series_commit = 'f87a8396'
series_new = {'Core/SeriesBackup.cs', 'Core/SeriesProfile.cs', 'tests/SeriesProfileTests.cs'}
# The pack's own changes on top of 0.6.0, each with its reason. Anything else that differs from 0.6.0 fails.
series_updates = {
    'src/SeriesSettingsButton.cs': [
        # RLO 1.0.x: leave factory_diplomas alone and write the eight offence_* toggles (Core/Gameplay/RloLine.cs).
        ('            foreach (var wanted in SeriesSettings.Options)\n',
         '            bool diplomasOff = DiplomasOff();\n'
         '            if (diplomasOff) lines.Add(RloLine.SeriesDiplomasOff);\n'
         '            foreach (var wanted in RloLine.SeriesOptions(foundList, diplomasOff))\n'),
        ('        // The main menu is open: its controller',
         '        static bool DiplomasOff()\n'
         '        {\n'
         '            var rlo = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == SeriesSettings.Rlo);\n'
         '            return RealLifeOverhaulPatch.OffOnRlo1 || RealLifeOverhaulPatch.IdsTakenBy(rlo);\n'
         '        }\n\n'
         '        // The series values for the loaded RLO: on 1.0.x without factory_diplomas and with its split offence toggles.\n'
         '        static IList<SeriesOption> Wanted(List<LiveOption> registered)\n'
         '        {\n'
         '            bool diplomasOff = DiplomasOff();\n'
         '            if (diplomasOff) Log.Info(RloLine.SeriesDiplomasOff);\n'
         '            return RloLine.SeriesOptions(registered.Select(r => r.Found).ToList(), diplomasOff);\n'
         '        }\n\n'
         '        // The main menu is open: its controller'),
        ('            Log.Info("Series settings: applying " + SeriesSettings.Options.Length + " values.");\n'
         '            var result = SeriesProfile.Apply(SeriesSettings.Options, registered,',
         '            var options = Wanted(registered);\n'
         '            Log.Info("Series settings: applying " + options.Count + " values.");\n'
         '            var result = SeriesProfile.Apply(options, registered,'),
        ('            var result = SeriesProfile.Compare(SeriesSettings.Options, Registered(),',
         '            var registered = Registered();\n'
         '            var result = SeriesProfile.Compare(Wanted(registered), registered,'),
        # The legacy stand-down: no button acts while HardModePatch.dll owns the gameplay.
        ('        {\n            try { run(); }\n', '        {\n            if (!GameplayFeatures.Active) return;\n            try { run(); }\n')],
    'src/Options.cs': [
        # The pack has one page: StatusPage registers and removes it, and calls AppendTo for the gameplay part.
        ('            Build();\n        }\n\n        // Called again', '            Refresh();\n        }\n\n        // Called again'),
        ('if (registeredId != null) Build();', 'if (registeredId != null) HARTModPack.StatusPage.RefreshGameplay();'),
        ('            if (registeredId == null) return;\n            try { OptionsService.RemoveModOptions(registeredId); }\n            catch (Exception) { }\n',
         '            if (registeredId == null) return;\n'),
        ('        static void Build()\n        {\n            try { OptionsService.RemoveModOptions(registeredId); }\n            catch (Exception) { }\n'
         '            var options = new ModOptions().AddHeader("hardmode_title");\n',
         '        public static void AppendTo(ModOptions options)\n        {\n'),
        ('            OptionsService.Register(registeredId, options);\n', ''),
        # Buttons whose captions Core/ButtonCaptions.cs fills in.
        ('AddButton("hardmode_series_apply",', 'AddButton(HARTModPack.Core.ButtonCaptions.ApplyLabelKey,'),
        ('AddButton("hardmode_series_restore",', 'AddButton(HARTModPack.Core.ButtonCaptions.RestoreLabelKey,'),
        ('AddButton("hardmode_series_compare",', 'AddButton(HARTModPack.Core.ButtonCaptions.CompareLabelKey,'),
        # The night chirping mute (1.1.0), the legacy stand-down guard and the RLO 1.0 diploma state (1.2.0).
        ('            foreach (var target in Rules.All.Where(r => r.Target != null)',
         '            options.AddSplitter().AddHeader("hardmode_nightsound_header");\n'
         '            AddRule(options, Rules.MuteRloNightChirping);\n'
         '            if (!NightChirpingPatch.Available) options.AddHeader("hardmode_nightsound_unavailable");\n'
         '            foreach (var target in Rules.All.Where(r => r.Target != null)'),
        ('if (rule.Enabled == value) return;', 'if (!GameplayFeatures.Active || rule.Enabled == value) return;'),
        ('                default: return "hardmode_state_missing";',
         '                case TargetState.OffOnRlo1: return "hardmode_state_off_on_rlo1";\n                default: return "hardmode_state_missing";')],
}
# Exact companion follow-up sources, reviewed as ordinary diffs. All other imported sources and defaults stay pinned.
companion_imports = json.loads((root / 'tools/companion-import-digests.json').read_text())
def source(revision, path):
    text = subprocess.check_output(['git', '-C', str(legacy), 'show', f'{revision}:{path}'], text=True)
    return text.replace('HardModePatchMod.HarmonyId', 'GameplayFeatures.HarmonyId').replace('HART. Mod Pack Patch', 'HART. Mod Pack').replace('[HART. Mode Patch]', '[HART. Mod Pack]')

# Nothing else that the pack imports changed between the two commits, so 0.6.0 is complete here.
changed = {p for p in subprocess.check_output(['git', '-C', str(legacy), 'diff', '--name-only', commit, series_commit, '--', 'Core', 'src', 'tests'], text=True).splitlines()
           if p.endswith('.cs') and p != 'src/HardModePatchMod.cs'}
assert changed == series_new | set(series_updates), f'Unported 0.6.0 changes: {sorted(changed ^ (series_new | set(series_updates)))}'
for path in sorted(changed):
    expected = source(series_commit, path)
    for before, after in series_updates.get(path, []):
        assert expected.count(before) == 1, f'{path}: {before}'
        expected = expected.replace(before, after)
    target = root / path.split('/')[0] / 'Gameplay' / Path(path).name
    assert target.is_file(), f'Missing imported file {path}'
    assert target.read_text() == expected, f'Unexpected change from 0.6.0 in {path}'
print(f'PASS {len(changed)} series settings files match 0.6.0: {len(series_new)} new ones unchanged, {len(series_updates)} with explicit pack deltas')

checked = 0
for folder in ('Core', 'src', 'tests'):
    paths = subprocess.check_output(['git', '-C', str(legacy), 'ls-tree', '-r', '--name-only', commit, folder], text=True).splitlines()
    for path in paths:
        if not path.endswith('.cs') or path == 'src/HardModePatchMod.cs':
            continue
        if path in series_updates:
            continue
        expected = source(commit, path)
        if path == 'Core/SeriesSettings.cs':
            expected = expected.replace('Self = "HardModePatch"', 'Self = "HARTModPack"')
        for before, after in reviewed_updates.get(path, []):
            assert before in expected, path
            expected = expected.replace(before, after)
        target = root / folder / 'Gameplay' / Path(path).name
        assert target.is_file(), f'Missing imported file {path}'
        if path in companion_imports:
            # Hash with LF line endings so a CRLF checkout matches the recorded digest.
            assert hashlib.sha256(target.read_bytes().replace(b'\r\n', b'\n')).hexdigest() == companion_imports[path], f'Unrecorded companion delta in {path}'
            checked += 1
        elif path not in adapters:
            assert target.read_text() == expected, f'Unexpected gameplay change in {path}'
            checked += 1
print(f'PASS {checked} imports match 0.5.0 with explicit RLO 0.50.0/option and pinned companion deltas; 1 lifecycle adapter reviewed separately')

manifest = json.loads((root / 'modpack.json').read_text())
series_path = root.parents[1] / 'youtube/hart-group/mods/modpack/modpack.json'
series = json.loads(series_path.read_text()) if series_path.exists() else {}
# Only the series repo's merge snapshot (it has packRelease) lists the pack's members. Without packRelease the file is
# the inventory of the recording PC, a different list. Current release pins live in this repo either way.
if 'packRelease' in series:
    assert [m['dll'] for m in series['mods']] == [m['assembly'] + '.dll' for m in manifest['members']]
    assert [m['required'] for m in series['mods']] == [m['required'] for m in manifest['members']]
    assert not any(m.get('dll') in ('HardModePatch.dll', 'PersistentCity.dll') for m in series['mods'])
    print('PASS series roster agrees with the merge snapshot')
else:
    print('SKIP series roster: ' + ('no packRelease snapshot in ' if series else 'not found: ') + str(series_path))
assert manifest['version'] == '1.3.2'
assert len([m for m in manifest['members'] if m['required']]) == 13
assert len([m for m in manifest['members'] if not m['required']]) == 3
assert not any(m['assembly'] == 'HardModePatch' for m in manifest['members'])
locale = json.loads((root / 'config/Locales/en.json').read_text())
old_locale = json.loads(subprocess.check_output(['git', '-C', str(legacy), 'show', f'{series_commit}:config/Locales/en.json'], text=True))
for key, value in old_locale.items():
    assert locale[key] == value.replace('HART. Mod Pack Patch', 'HART. Mod Pack').replace('HART. Mode Patch', 'HART. Mod Pack'), key
assert all(isinstance(m['workshopId'], int) for m in manifest['members'])
assert next(m for m in manifest['members'] if m['assembly'] == 'RealLifeOverhaul')['testedVersions'][-2:] == ['1.0.5', '1.0.*']
print('PASS current release pins and numeric Workshop IDs; 13 required, 3 optional; imported locale labels retained')

text = (root / 'workshop/DESCRIPTION.bbcode.txt').read_text()
for heading in ('Still being playtested', 'Series settings', 'Our own rules', 'Fixes for other mods', 'Mod updates'):
    assert heading in text
for placeholder in ('THRIVING_RIVALS_ID', 'CITY_PERFORMANCE_ID'):
    assert placeholder not in text
for item_id in ('3825350971', '3825351532'):
    assert text.count('id=' + item_id) == 1
assert 'Supports reviewed RLO 0.50.0' in text and 'RLO features run only on reviewed RLO 0.50.0 and 1.0.x releases' in text
assert 'Mute RLO night chirping' in text
listing = text.split('[h2]The mods in the pack[/h2]')[1].split('[h2]Optional[/h2]')[0]
assert 'Mod Pack Patch' not in listing
assert listing.count('[*]') == 13
assert 'https://www.paypal.com/donate/?hosted_button_id=Q8KVURCRBFLQN' in text.strip().splitlines()[-1]
assert 'adds nothing to your save' not in text
for tag in ('h2', 'list', 'b', 'url'):
    assert len(re.findall(r'\[' + tag + r'(?:=[^\]]*)?\]', text)) == text.count(f'[/{tag}]'), tag
print('PASS merged Workshop BBCode sections, 13-member list, published IDs, RLO 0.50.0, night mute and final PayPal link')

archive = root / 'build/HARTModPack-1.3.2.zip'
expected_hash = (root / 'build/HARTModPack-1.3.2.zip.sha256').read_text().split()[0]
assert hashlib.sha256(archive.read_bytes()).hexdigest() == expected_hash
file_hashes = dict(line.split('  ', 1)[::-1] for line in (root / 'build/HARTModPack.sha256').read_text().splitlines())
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    assert sorted(z.namelist()) == sorted('HARTModPack/' + n for n in file_hashes)
    for n, digest in file_hashes.items():
        assert hashlib.sha256(z.read('HARTModPack/' + n)).hexdigest() == digest, n
        assert z.read('HARTModPack/' + n) == (root / 'build/HARTModPack' / n).read_bytes()
    assert hashlib.sha256(z.read('HARTModPack/Dependencies/0Harmony.dll')).hexdigest() == '7b9e756306fa3d7620e02a857c8927a6ab04973f9bd8a77d3866700a6deac55c'
    dlls = sorted(n for n in z.namelist() if n.endswith('.dll'))
    assert dlls == ['HARTModPack/Dependencies/0Harmony.dll', 'HARTModPack/HARTModPack.dll'], dlls
    assert z.read('HARTModPack/modpack.json') == (root / 'modpack.json').read_bytes()
print(f'PASS ZIP CRC, exact {len(file_hashes)}-file inventory, every payload hash, one root DLL and pinned Harmony only')
