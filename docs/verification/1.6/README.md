# Verification, RimWorld 1.6.4871

A subset of the scenarios of this mod was run in the real game on RimWorld 1.6 on 2026-11-27: `Version.txt` read `1.6.4871 rev598` (Steam build 23969874; the game's own results file reports `1.6.4871 rev600`), through the shared scenario runner (a git submodule of the development repository, not part of this tree). The machine's Steam copy was switched from the 1.7 branch to the 1.6 branch for these runs and switched back afterward (see the last section). `results.txt` in this folder has the exact command, run folder, duration and result line of every run, in the order they were run, failures included.

## Results

Every scenario named by the load check, one scenario per door family, the lever and button rules, the gravship scenarios and the save and reload scenario passed on 1.6 once the 1.6 launches were set up to run in a window (next section). Before that, the scenarios that use the float menu failed, as listed.

| What | Command (every one with `--timeout 290`) | Result, duration |
|---|---|---|
| Load: the mod loads with no error, ghosts keep the door art | `scripts/run-scenarios -s startup-loads-mod-content-with-no-errors,startup-placement-ghosts-keep-the-door-art-of-a-door-and-the-icon-of-a-vanilla-door` | pass, 2 of 2, 20 s headless and 14 s windowed |
| Standard doors (double, triple), curtains, jail door | `-s doors-double-and-triple-occupy-their-cells-and-a-colonist-walks-through,doors-curtains-and-jail-door-occupy-their-cells-and-a-colonist-walks-through` | pass, 2 of 2, 24 s headless and 47 s windowed |
| Autodoors (1x1, 2x1, 3x1) | `-s doors-autodoors-occupy-their-cells-and-a-colonist-walks-through,remote-autodoor-opens-and-closes-by-button-and-by-lever,remote-ph-autodoordouble-opens-and-closes-by-button-and-by-lever,remote-ph-autodoortriple-opens-and-closes-by-button-and-by-lever` | headless: 1 pass, 3 FAIL (36 s); windowed: pass, 4 of 4 (55 s) |
| Remote garage doors (1x1, 2x1, 3x1) with a button and a lever | `-s remote-ph-doorremotesingle-...,remote-ph-doorremotedouble-...,remote-ph-doorremotetriple-opens-and-closes-by-button-and-by-lever` (full names in `results.txt`) | headless: 0 pass, 3 FAIL (41 s); windowed: pass, 3 of 3 (43 s) |
| Blast doors (1x1, 2x1, 3x2) with a button and a lever, and the 3x2 ring | `-s remote-ph-doorblastsingle-...,remote-ph-doorblastdoor-...,remote-ph-doorthickblastdoor-opens-and-closes-by-button-and-by-lever,doors-the-thick-blast-door-ring-holds-its-six-cells-and-closes-a-room` | headless: 1 pass, 3 FAIL (46 s); windowed: pass, 4 of 4 (59 s) |
| The lever closes what it opens; the lever and button rules | `-s remote-a-door-held-open-by-its-own-command-closes-by-its-lever,remote-a-door-secured-remotely-is-forbidden-...,remote-a-lever-turned-off-while-an-item-blocks-the-doorway-...,remote-removing-a-linked-door-or-remote-...,remote-the-float-menu-on-a-linked-lever-reads-use-door-lever-in-the-game-language` | headless: 0 pass, 5 FAIL (25 s); windowed: pass, 5 of 5 (24 s) |
| Gravship and orbit scenarios (Odyssey) | `scripts/run-all --launches 2` | pass, 3 of 3 (38 s) |
| Save and reload (two game launches) | `scripts/run-all --launches 3` | pass in both launches (44 s) |
| Mod list warning, windowed | `scripts/run-scenarios --windowed --save-screenshots docs/verification/1.6 --stage-mod TestRunner/Fixtures/original-doors-expanded --stage-mod TestRunner/Fixtures/deco-doors-expanded -s screenshot-mod-list-warns-when-the-original-doors-expanded-or-deco-is-also-enabled` | pass, 1 of 1 (17 s) |
| One picture of each door family closed and open, windowed | `scripts/run-scenarios --windowed --save-screenshots <scratch folder> -s screenshot-each-door-family-closed-and-open`, then `scripts/crop-door-shots <run folder>/screenshots docs/verification/1.6` | pass, 1 of 1 (46 s) |

Each command ran once with the final code; the headless attempts above ran first and failed, the windowed ones were the next run of the same scenarios after the setting below. The 1.6 launch numbers of `scripts/run-all --list-launches` were the same as on 1.7 (31 launches).

## The headless failures on 1.6, and why they are not recorded as passes

On 1.6, 14 scenarios failed headless (3 autodoor, 3 remote, 3 blast and 5 lever scenarios), all with the same cause. The message in each: `the colonist's float menu on PH_DoorLever has no enabled option "Use door lever"; the options are: ` (an empty list), with a line such as `8 error(s) reached the game log: Exception in WorkGiverOptionProvider_WorkGivers.GetWorkGiversOptionsFor for PH_UseRemoteButton: System.TypeInitializationException: The type initializer for 'Verse.Text' threw an exception. ---> System.ArgumentException: You can only call GUI functions from inside OnGUI.` The frames in the `Player.log` of the failing lever run (read on 2026-11-27) put the throw inside the game's own `Verse.FloatMenuOption` constructor (`SetSizeMode`, then `set_Label`), called from `RimWorld.FloatMenuOptionProvider_WorkGivers.GetWorkGiverOption`. A 1.6 headless game (`-batchmode`) allows GUI calls only inside `OnGUI`, which does not run there, so the game cannot build any float menu option. This is the shared runner's documented 1.6 restriction, not a defect of this mod: the cause is in the game's code, the mod's patch is not among the throwing frames, and the same scenarios pass on 1.7 and, below, on 1.6 in a window.

The fix is the runner's own setting for this case: `"guiPassOnUnity": true` in `rimhunter-runner.json`, which on 1.6 runs every launch in a window with the whole scenario run from `OnGUI`. It has no effect on 1.7 (the runner's documentation says so; the restored 1.7 game passed its load scenario with the setting present). With it, every scenario above passed on 1.6, so no door code was changed.

## Screenshots

`01-mod-list-incompatibility-warning` (the mod list with the stand-in for the original Doors Expanded enabled) and the 16 door pictures (`standard-double-door-closed` to `blast-door-open`, the same names and scenario as in `docs/verification/1.7`) were taken on 1.6. The 1.6 window is 3840x2400, so `scripts/crop-door-shots` scales its crop box to the frame. 1.6 runs windowed launches through X11 (the shared runner's documentation says so); these launches needed no `WAYLAND_DISPLAY`, and none was given.

## Known limits

- Run on 1.6: only the scenarios in the table. Not run on 1.6: the other Core scenarios (placement, rooms, fire, research, stuck-open, rotation), the ten door sweeps, the translation launches, every expansion launch (Royalty, Ideology, Biotech, Anomaly, Odyssey with the 29 and the sweeps), and the Anomaly containment launch. They are not known to fail or pass there.
- Everything that `docs/verification/1.7/README.md` lists as unobserved is unobserved on 1.6 as well, and the 1.6 pictures are one view of each door, facing north.
- The float menu scenarios need a window on 1.6, so they cannot run headless there (above); a 1.6 run of them needs a logged-in desktop.
- The mod list picture is of stand-in mods, as on 1.7 (`docs/verification/1.7/README.md`).
- The original's own startup code threw on 1.7 and applied no patch. Whether it also fails on 1.6 was not run; the original was not launched on either version.
- The 1.6 build compiles with 1 warning (CS0114, `Building_DoorRemote.Forbidden` hides the inherited `Building_DoorExpanded.Forbidden`, in code from the original). The Harmony patches are also checked against both reference assemblies without a game: `dotnet test --project Tests/DoorsExpanded.Tests --filter-class "*HarmonyTargetTests"` passed, 4 of 4.
- The runner's flaky-launch limits (an unexplained Anomaly flake, a vanilla log error in about 1 of 10 battle executions on earlier mods, the map of one seed differing between launches) are in `docs/verification/1.7/README.md`; none appeared here.

## How the Steam copy was switched, and back (for the next time)

The branch is chosen in Steam's app manifest for RimWorld (app 294100): `steamapps/appmanifest_294100.acf`, key `BetaKey` in the `UserConfig` block (the 1.7 branch is `unstable`); `MountedConfig` holds what is installed. Steam rewrites the file from memory while it runs, so edit it only while Steam is closed. It needs the machine owner's approval each time; it was given for this run by the owner before the runs, which are dated 2026-11-27.

1. Check that neither RimWorld nor Steam is being used by someone else (`pgrep -x RimWorld`, `pgrep -x steam`, and that the runner's game lock is free). Reading is fine; never stop a process by name.
2. Back up the manifest: `appmanifest_294100.acf.bak-rimhunter-<timestamp>` beside it, and two copies outside the game folders (one in a backup folder, one beside the run's notes).
3. Close Steam with `flatpak run com.valvesoftware.Steam -shutdown` and confirm `pgrep -x steam` prints nothing.
4. Remove the line `"BetaKey" "unstable"` from the `UserConfig` block only.
5. Start Steam with `gtk-launch com.valvesoftware.Steam`. It queues the update at startup. After it finished here, `Version.txt` read `1.6.4871 rev598`, the manifest `buildid` was 23969874, and `MountedConfig` no longer had a `BetaKey`.
6. Run the scenarios, record each result.
7. Back to 1.7: back up the manifest again, close Steam the same way, add `"BetaKey" "unstable"` back into the `UserConfig` block (do not copy the old backup over the manifest: its build id and depot manifests are stale), start Steam, and wait until `Version.txt` reads a `1.7.` build. The return can deliver a newer 1.7 build than before: an earlier mod's return went from 1.7.5011 to 1.7.5013. Windowed 1.7 runs need `--game-env WAYLAND_DISPLAY=wayland-0` again after it.

Here: before the switch `Version.txt` read `1.7.5021 rev1365` (build id 26958795); after the switch back it read `1.7.5021 rev1365` again (build id 26958795, `MountedConfig` had its `BetaKey` back), the same build, not a newer one. `scripts/run-scenarios -s startup-loads-mod-content-with-no-errors` passed on the restored 1.7 game (run folder `20261127-212911-1932518`, 17 s).
