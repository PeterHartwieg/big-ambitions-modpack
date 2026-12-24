# Changelog

## Unreleased

- The Mods page shows whether your settings match the HART series: a summary under the Apply button and one line per mod with the options that differ and their current values. Player.log lists every one by ID.
- The series settings reminder says how many settings differ. It no longer shows when they already match.
- "Check again" updates the text on the open page without rebuilding every mod's options, unless the number of lines changes.
- Long lines in the pack's section of the Mods page no longer run into the lines around them. Each row is as tall as its text.
- With HardModePatch loaded, the Mods page says why there is no comparison: "Series check paused: HardModePatch 0.5.0 manages these settings".

## 1.2.0 (13 November 2026)

- The pack now works with Real Life Overhaul 1.0.x.
- Factory diplomas are off on RLO 1.0, because RLO now uses those course ids. The series button skips them.
- The series button sets RLO 1.0's offence toggles.
- The rent rule now only applies to rents you pay.

## 1.1.1 (28 October 2026)

- The series and member-check buttons show their real names again instead of "YOUR TEXT HERE".
- Applying the HART series settings from the main menu no longer logs an error.
- Big Copilot Link can read the pack's HART settings for planning. Gameplay is unchanged.
- Also accepts the reviewed RLO 0.50.0 companion build (DLL SHA-256 `1f7647f2e188a43e…`), so every integrated RLO rule, BizMan reasons and the night chirping mute run on it too.
- With a Workshop and a ModsLocal copy both on, the copy that takes over keeps the factory diploma machine gate instead of losing it until restart.

## 1.1.0 (23 October 2026)

- Supports reviewed RLO 0.50.0, retaining 0.49.0. All existing RLO contracts match; extend the main and BizMan presentation allowlists.
- Add Mute RLO night chirping, on by default and in the series preset. Mute only the generated cricket AudioSource; restore its prior mute state when disabled or unloaded without changing RLO settings.
- Fill in the published Thriving Rivals and City Performance Workshop IDs.
- Integrate all HardModePatch 0.5.0 settings, gameplay rules, compatibility fixes and the RLO hash guard into HARTModPack.dll. Preserve rule defaults, preset values and save markers.
- Put the series button, rule toggles and member status on one HART. Mod Pack page.
- Stop the integrated gameplay if HardModePatch.dll is loaded, in either load order. Show one notice to unsubscribe from Mod Pack Patch, remove any ModsLocal copy and restart. Keep the member checker available.
- Remove HardModePatch from required members. Thriving Rivals and City Performance remain separate requirements.
- Package pinned Harmony in Dependencies/; no other mod DLLs are bundled.
- Offline validation and merged-runtime acceptance are recorded in docs/merge-1.1.0.md.

## 1.0.0 (22 October 2026)

- First release. Checks required pack members, turns on subscribed required mods the game left off, and reports missing, failed, duplicate or untested members.
- Uses the approved HART. Thriving Rivals and HART. Mod Pack Patch names.
- Apply HART series settings in Mod Pack Patch to enable Economy Expansion-inspired equipment utilities and office IT on RLO, replacing the flat 2x/3x rent increase. Existing signed leases retain their stored rent.

First release, the Workshop item for the HART modded series pack.

- Finds the 14 required and 3 optional pack mods by their DLL's assembly name, wherever they come from.
- Turns on required members that Steam downloaded but the game left switched off, then asks for one restart. It only ever adds to the game's list of enabled Workshop mods, never removes, turns each item on at most once, leaves optional members alone and never turns on Persistent City.
- Checks the pack once per launch and shows one notice for missing, switched-off, failed or untested members, and for mods loaded from both the Workshop and ModsLocal. A click hides it until the list changes or the pack updates.
- Reminds you once to apply the series settings from HART. Mod Pack Patch's "Apply HART series settings" button.
- Settings > Mods > HART. Mod Pack lists every member's state and version, with a "Check again" button.
- Recognizes Campaign Objectives 1.2.1 after a Mac integration check of the series settings, new game, midnight and save/reload.
- No Harmony.
