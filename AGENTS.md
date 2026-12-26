# HART. Mod Pack

Workshop pack manager and integrated gameplay patches for Big Ambitions. Read `README.md`, `docs/merge-1.1.0.md` (gameplay merge rules), and `docs/performance-ownership.md` (City Performance boundary) as needed. Sibling docs: `../hart-group/docs/series-2/modpack-release-plan.md`, `../hart-group/mods/modpack/modpack.json`.

## Commands
- Build and package: `tools/build.sh` (calls `tools/package.py`)
- API check: `tools/check-api.sh`
- Core tests: `dotnet test tests/HARTModPack.Core.Tests.csproj`
- Pre-release offline suite: `tools/check-all.sh <targetsDir> <unreviewedRloDll> <dynamicRivalsDll> <rivalBalanceDll>` and `tools/check-merge.py`

## Constraints
- Never commit game DLLs, other authors' mod DLLs, decompiled code, or save files.
- Pure logic and player-facing strings belong in `Core/` (`netstandard2.0`, no game/Unity types) with tests; keep `src/` thin.
- Pack management uses public game classes only; add every new game call and its update risk to `README.md`'s API table.
- Imported gameplay (`src/Gameplay/`) uses checksum-pinned Harmony under owner prefix `hartmodpack.gameplay`, keeps original `HardModePatch` namespaces/save keys, keeps the legacy-DLL stand-down guard in both load orders, and lists all touched methods in `ResolveHooks`. Review changed target bodies before adding hashes.
- Ownership: City Performance owns discovery/performance hooks; Mod Pack owns gameplay and compatibility.
- Match members by assembly simple name (confirm via `tools/VersionProbe`), never by Workshop ID. Never disable a mod, write to `ModsLocal`/Workshop folders, or auto-enable Persistent City or optional members.
- Save compatibility: `hartmodpack:members` (`Core/SaveRecord.cs`) lives in player saves; bump `SaveRecord.Format` on schema changes and keep reading older formats.
- Release version sync (`tools/package.py` rejects mismatches): update `Pack.Version`, `src/HARTModPackMod.cs` assembly attributes, `Core/TestedVersions.cs` (+ pinning test), `modpack.json`, `CHANGELOG.md`, and `workshop/WORKSHOP.md` together.
- Mark `README.md` checks `checked` only after in-game runs (Steam paths cannot be tested on the Mac rig).
- Docs and shipped text: plain words, sentence-case headings, active voice, no em dashes.
