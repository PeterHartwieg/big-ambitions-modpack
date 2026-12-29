# Changelog

## 1.3.2 (29 December 2026)

- The Hyperreal map-return fix works with POLYMODS HYPERREAL 1.1.4 again. The pack had left it off since that update because the code hadn't been reviewed. Hyperreal 1.1.4 doesn't reset the exposure history itself, so the fix is still needed.
- Tested versions updated to the current Workshop builds: City Performance 0.8.0, HART. Street Food 0.10.14 and Campaign Objectives 1.3.0 no longer show as untested.
- Checked with Real Life Overhaul 1.0.56. Every Real Life Overhaul rule runs as it did on 1.0.5, and factory diplomas stay off.
- Not yet tested in the game. Only offline checks have run so far; in-game testing follows.

## 1.3.1 (25 December 2026)

- New button: **Put back my settings from before the series settings**. **Apply HART series settings** now records what each option held before it changes it, and this button puts those values back, including for mods that aren't loaded. An option you changed yourself afterwards is left alone. Main menu only; restart the game afterwards. It can't undo a press made with 1.3.0 or earlier, which kept no record.
- New button: **Compare my settings with the series**. It counts how many of the series values you have and lists the differences in `Player.log`. It changes nothing and also works in a game.
- A series settings notice is no longer dropped because an earlier one is still on screen.
- These are the Mod Pack Patch 0.6.0 changes, built into the pack. Don't install the patch next to the pack.
- Not yet tested in the game. Only offline checks have run so far; in-game testing follows.

## 1.3.0 (25 December 2026)

- Each save now remembers which pack mods it was played with. When you load it and a required one isn't running, or is older than before, a notice names it so you can leave without saving over what that mod added.
- Player.log lists every pack mod that changed since the save was last made, including updates to mods that don't show a version.
- Not yet tested in the game. Peter approved shipping 1.3.0 on 25 December 2026 without independent rig proof. That in-game proof is pending as a follow-up after 29 December 2026.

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
