# HART. Mod Pack: Workshop upload

Prepared for Peter to publish. No upload is performed by the build tools.

**Title:** `HART. Mod Pack`

**Version:** `1.3.1`

**Target build:** `3682`

Supports reviewed RLO 0.50.0 and Real Life Overhaul 1.0.x. Includes the default-on Mute RLO night chirping option.

**Mod folder:** `HARTModPack` from `build/HARTModPack-1.3.1.zip`. One root DLL, pinned Harmony under Dependencies, one preview.png. Remove a temporary ModsLocal upload copy before subscribing to the Workshop copy.

**Description:** paste [DESCRIPTION.bbcode.txt](DESCRIPTION.bbcode.txt). The published Thriving Rivals (3825350971) and City Performance (3825351532) IDs are filled in. These two mods remain separate required items. Steam rejects descriptions of 8000 UTF-8 bytes or more, so keep the file under that (`wc -c`). `tests/WorkshopDescriptionTests.cs` checks it.

**Change note:** paste [CHANGENOTE-1.3.1.bbcode.txt](CHANGENOTE-1.3.1.bbcode.txt).

**Thumbnail:** existing `workshop/preview.png`. No new art was created for this merge.

Remove HART. Mod Pack Patch from Required items. Its old Workshop item should use the short description in the patch repository's `workshop/DESCRIPTION.bbcode.txt`. Do not upload another active patch DLL. The new pack yields to a loaded HardModePatch.dll and tells the player to unsubscribe, remove any ModsLocal copy and restart. Apply the series settings and personal choices on the Mod Pack page afterwards.

## Required items

Set these on the Workshop page (Edit page > Add/Remove Required Items). Not the optional ones.

- [ ] Real Life Overhaul, 3816536560
- [ ] Dynamic Rivals, 3801170388
- [ ] HART. Thriving Rivals (formerly HART Rival Balance), 3825350971
- [ ] City Performance, 3825351532
- [ ] HART. Street Food (Food Trucks), 3822355169
- [ ] HART. Self Driving (Driven Rides), 3819853552
- [ ] HART. RDSTR (Roadster), 3821783833
- [ ] Alcware - Seasons, 3803289067
- [ ] Alcware - Retail Expansion, 3801675050
- [ ] Internet Cafe, 3796860957
- [ ] Bakery - V1.2, 3810927743
- [ ] POLYMODS HYPERREAL, 3803756901
- [ ] Campaign Objectives, 3807225297

Leave out Camera Tools (3743579410), HART Free Camera (3806807684), Big Copilot Link (3806322395) and Persistent City.


See [migration and validation](../docs/merge-1.1.0.md). The merged build has not yet had native or Workshop acceptance.
