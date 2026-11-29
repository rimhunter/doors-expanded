# Doors Expanded (rimhunter)

A continuation of [Doors Expanded](https://steamcommunity.com/sharedfiles/filedetails/?id=1316188771) by jecrell, for RimWorld 1.6 and 1.7, by rimhunter. It is built from jecrell's own source, [jecrell/DoorsExpanded](https://github.com/jecrell/DoorsExpanded), as of its last commit (5bb1575, 2024-04-20), with credit to lbmaian, who rewrote the mod for RimWorld 1.1 to 1.4 and is an author of the original. rimhunter claims no ownership of the original, and will hand the mod back or take it down at jecrell's request.

Adds new types and sizes of doors to RimWorld and an extensible framework for other mods to add such doors.

Currently included:
* Doors (2x1, 3x1) - Double/triple sized vanilla doors.
* Curtains (Tribal) (1x1, 2x1, 3x1) - Fragile, flammable, and made of fabric, these curtains provide fast movement through buildings.
* Jail Door (1x1) - Stronger door to keep prisoners inside.
* Gates (2x1) - Stylized doors perfect for meeting pre-industrial needs.
* Remote Doors (1x1, 2x1, 3x1) - Garage-style doors that can be opened by remote buttons or levers.
* Blast Doors (1x1, 2x1, 3x2) - Incredibly tough and secure doors used to keep greater threats at bay. Also can be opened by remote buttons or levers.
* Autodoors (2x1, 3x1) - Double/triple sized autodoors. All autodoors (including vanilla 1x1 autodoor) also can be opened by remote buttons or levers.

Commissioned by CMDR Toss Antilles.
Major rewrite by lbmaian.

It needs Harmony. Do not run another Doors Expanded build alongside this one. RimWorld's mod list warns you when the original (Workshop 1316188771), the Doors Expanded Continued mod (Workshop 3532342422, which uses the original's package id), lbmaian's Doors Expanded (Dev) (Workshop 2195733555, whose description says its package id is not changed) or DECO (Workshop 3743335462) is enabled together with it.

## Known limits

- A player asked on 2025-12-11, in the Workshop comments of "Doors Expanded Continued", that the 3x2 blast door withstand a Diabolus' beam. That is a balance change, not a defect, so the door keeps the original's hit points and has no such resistance. (Its 2,000 hit points now count in the containment strength of an Anomaly holding room; before, the game did not count a door two cells deep at all.)
- In orbit (Odyssey), a closed door made of a metal keeps the air of its room and one of wood, stone, cloth or leather lets it out, as the game's own door does. Not checked in the game: the air leaving through a door while it stands open, and the vacuum overlay.
- A button or lever that is removed leaves its doors linked to it until the save is reloaded, as in the original: the door still offers "Disconnect button or lever", and "Secured remotely" stays on until you switch it off. Connecting the door to another button or lever works at once.

- Verified in the real game on 2026-11-27: on RimWorld 1.7.5021 every scenario passed (`docs/verification/1.7` has the commands, results, pictures and `results.txt`); on RimWorld 1.6.4871 the load check, one scenario for each door family, the lever and button rules, the gravship scenarios and the save and reload scenario passed (`docs/verification/1.6`). On 1.6 the other scenarios, the sweeps and the expansion launches were not run, and the scenarios that use the float menu need a window there.
- The lever sets the game's own hold-open state to the lever's state on every press, so a press overrides the door's own "Hold open" toggle; a scenario covers it.
- The rotation buttons of the placement window (the replacement of the game's `GUIDoRotationControls`) have no scenario: they are drawn in an immediate window, which a headless launch does not run.
- The check that a room made with a large door forms the same rooms and regions as a one-cell door is made against the game's one-cell door and its two-cell `OrnateDoor`, not against the original's own build, because the original was never run on RimWorld 1.7.
- No scenario or picture shows: how the art looks at every rotation and size (one door of each family is photographed, facing north, on each game version), the rotation buttons of the placement window (drawn in a window a headless launch does not run), sounds, the air leaving an orbit map through an open door, the landing cutscene, or a saved game made with the original on RimWorld 1.5 (none was available; the save test uses this mod's own doors). No other door mod was loaded together with this one. The mod list warning was shown with stand-in mods that carry the package ids of the original and of DECO, not with the real mods.

## Bugs

Report bugs at [github.com/rimhunter/doors-expanded/issues](https://github.com/rimhunter/doors-expanded/issues), with your log file.

## License

The original is Copyright (c) 2020 jecrell, under the MIT License. `LICENSE` is jecrell's file, unchanged. This version is modified: every change is dated in `CHANGELOG.md`, and `NOTICE` names the authors. The preview image is new, drawn by rimhunter with `scripts/make-art`; the original's three preview images are not used, because the original's repository holds no license for them beyond the MIT License of the repository as a whole.

### Textures and sounds

The original's repository holds one license text, the MIT License in `LICENSE`. No texture, sound or translation file has a license of its own. No file has license metadata. The only license that applies to them is the repository's MIT License, and whether that notice covers art and audio contributed by others is a legal reading nobody has settled. They are kept because the original ships them under that one notice and the mod needs them.

Commits under the name Matthew Walls are jecrell's: the original's history uses both names, and jecrell owns the repository.

- Textures (`Textures/`, 58 PNG files): added to the original's repository by jecrell (2017 to 2019 and 2024; commits under the name Matthew Walls included, see above), by lbmaian (2020), and by InsanityPrelude (2020), who added the 1x1 blast door art: `BlastDoorSingleUI.png`, `BlastDoorSingleUI_m.png`, `DoorBlastDoorSingle.png`, `DoorBlastDoorSingle_m.png` and `DoorBlastDoor_MoverSingle.png`. None has a license of its own.
- Sounds (`Sounds/`, 8 OGG files): `BlastDoorOpen.ogg`, `BlastDoorClose.ogg`, `CurtainOpen.ogg`, `CurtainClose.ogg`, `JailDoorOpen.ogg` and `JailDoorClose.ogg` were added by jecrell in 2018; `GarageOpen.ogg` and `GarageClose.ogg` in 2019 in a commit under the name Matthew Walls. None has a license of its own. The curtain and jail door sounds were converted from MP4 audio, so where the sound first came from is not known. None matches a sound of the game byte for byte.
- Left out on purpose: five textures that are RimWorld's own art placed at the game's own texture paths (`Autodoor_Mover`, `Autodoor_MenuIcon`, `DoorSimple_Mover`, `DoorSimple_MenuIcon` and `Door_Blueprint`), because they belong to Ludeon, and the original's Photoshop source files, unused textures and unused silent sound, which the mod does not read.

### Translations

Translations, from the original: Chinese (Simplified) by Juijote, French by qux, Korean by MarinHigh, Polish by sma342, Portuguese (Brazil) by Freewayz, Russian by kr33man and Spanish by Crusader (each has a credit file in the original); German by Erdnussbrot and Japanese by Proxyer (named in the original's changelog; no credit file); Portuguese by Freewayz (named on the original's Workshop page; no credit file). English is jecrell's and lbmaian's. lbmaian added machine translations for the blast doors where applicable. No translation has a license of its own.

Portions of the materials used to create this content / mod are trademarks and / or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content / mod is not official and is not endorsed by Ludeon.

This mod accepts no donations. If you want to thank someone, thank jecrell.
