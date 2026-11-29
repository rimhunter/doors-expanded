using System;
using System.Linq;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class RemoteDoors
    {
        [Scenario("doors-the-thick-blast-door-ring-holds-its-six-cells-and-closes-a-room", MapSize = 50, MaxSeconds = 150)]
        static void ThickRing(ScenarioContext s) {
            var door = DoorFacts.RemoteOf("PH_DoorThickBlastDoor");
            var controls = DoorFacts.Sides.ToDictionary(f => f, f => {
                using (var control = DoorRing.BuildVanilla(s, f)) {
                    control.Close();
                    s.AreEqual(23, control.Walls.Count, "walls in the one-thick ring of the one-cell door facing " + f.ToStringHuman() + " (7x7 minus the 25 interior cells and the door)");
                    return control.ReadRooms();
                }
            });
            foreach (var facing in DoorFacts.Sides) {
                var rotation = DoorFacts.PlacedRotation(door, facing);
                using (var ring = DoorRing.Build(s, door.Def, facing, rotation, door.Stuff)) {
                    var what = door.Def + " in the wall facing " + facing.ToStringHuman() + " with rotation " + rotation.ToStringHuman();
                    s.AreEqual(rotation.ToStringHuman(), ring.ActualRotation.ToStringHuman(), "the rotation of " + what);
                    s.AreEqual(DoorFacts.ThickFootprint(rotation), ring.DoorOffsets(), "the six cells (offsets from the placement cell) held by " + what);
                    s.AreEqual(2, ring.Thickness, "the wall thickness of the ring around " + what + " (the door is two cells deep)");
                    s.AreEqual(50, ring.Walls.Count, "walls in the two-thick ring around " + what + " (9x9 minus the 25 interior cells and the 6 door cells)");
                    s.Check(ring.DoorCells.All(c => !ring.Interior.Contains(c)), "no cell of " + what + " lies inside the room");
                    ring.Close();
                    s.Check(!ring.Door.Open, what + " should be closed at rest");
                    var reading = ring.ReadRooms();
                    var control = controls[facing];
                    Console.WriteLine("DOORRUN thick ring " + what + ": " + reading);
                    s.AreEqual(control.InteriorCells, reading.InteriorCells, "the cells of the room closed by " + what + " compared with the one-cell door");
                    s.AreEqual(25, reading.InteriorCells.Split(' ').Length, "the room closed by " + what + " should hold the 25 interior cells");
                    s.Check(reading.InteriorIsProperRoom, "the room closed by " + what + " should be a proper room");
                    s.Check(!reading.InteriorIsOutdoors, "the room closed by " + what + " should not be outdoors");
                    s.Check(reading.DoorRoomIsDoorway, "the cells of " + what + " should be doorway rooms");
                    s.AreEqual(6, reading.DoorRooms.Count, "doorway rooms of " + what + " (one per door cell, as for the game's own two-cell door)");
                    s.AreEqual(control.AllRooms - 1 + 6, reading.AllRooms, "rooms on the map with " + what + " (the one-cell door's count with its doorway room replaced by six)");
                    s.Check(!reading.InteriorIsOutsideRoom, "the room closed by " + what + " should not be the room outside");
                    ring.Close();
                    var walks = ring.SendIn(facing, new[] { Walker.Colonist, Walker.Prisoner, Walker.WildAnimal });
                    foreach (var walk in walks) Console.WriteLine("DOORRUN thick ring walk " + what + ": " + walk);
                    var colonist = walks.Single(w => w.Kind == Walker.Colonist);
                    s.Check(colonist.StandsAtDestination, "a colonist should end inside the room after walking through " + what + ": " + colonist);
                    s.Check(colonist.DoorOpenWhileAtDoor, what + " should open for the colonist");
                    foreach (var blocked in walks.Where(w => w.Kind != Walker.Colonist))
                        s.Check(!ring.Interior.Contains(blocked.End) && !ring.DoorCells.Contains(blocked.End), "a " + blocked.Kind + " should stay out of the room and the door cells of " + what + ": " + blocked);
                    ring.Close();
                    s.Check(!ring.Door.Open, what + " should close again after the colonist has passed");
                }
            }
            s.RequireNoLogErrors();
        }

        static void CheckState(ScenarioContext s, RemoteRig rig, Building remote, bool open, string what) {
            s.AreEqual(open, rig.Door.Open, "the game's open state of " + rig.Fact.Def + " right after " + what);
            s.Check(open ? rig.ShowsOn(remote) : rig.ShowsOff(remote), remote.def.defName + " should show its " + (open ? "on" : "off") + " graphic after " + what + "; it shows " + remote.Graphic.path);
            s.Tick(RemoteRig.HeldTicks);
            s.AreEqual(open, rig.Door.Open, "the game's open state of " + rig.Fact.Def + " " + RemoteRig.HeldTicks + " ticks after " + what);
        }

        static void Use(ScenarioContext s, RemoteRig rig, Building remote, bool byFloatMenu, bool expectOpen, string what) {
            var pressed = byFloatMenu ? rig.PressByFloatMenu(remote, out var failure) : rig.PressByCommand(remote, out failure);
            if (!pressed) {
                s.Fail(what + ": " + failure);
                return;
            }
            if (!expectOpen) s.RunUntil(() => !rig.Door.Open, RemoteRig.CloseMaxTicks);
            CheckState(s, rig, remote, expectOpen, what);
        }

        static void OpenAndClose(ScenarioContext s, string def) {
            var door = DoorFacts.RemoteOf(def);
            foreach (var facing in DoorFacts.Sides) {
                using (var rig = RemoteRig.Build(s, door, facing)) {
                    var where = def + " facing " + facing.ToStringHuman();
                    s.Check(!rig.Door.Open, where + " should be closed at rest");
                    var useButton = RemoteRig.UseGizmo(rig.Button);
                    s.Check(useButton != null && useButton.Disabled && useButton.disabledReason == "PH_UseButtonOrLeverNoConnection".Translate().ToString(),
                        "the button's \"Use\" command should be disabled for want of a linked door before linking " + where + "; commands: " + RemoteRig.GizmoLabels(rig.Button));
                    s.Check(!RemoteRig.HasDisconnect(rig.Door), where + " should offer no \"Disconnect\" before it is linked");

                    rig.Link(rig.Button);
                    s.Check(RemoteRig.UseGizmo(rig.Button) is { Disabled: false }, "the button's \"Use\" command should be enabled once " + where + " is linked to it");
                    s.Check(RemoteRig.HasDisconnect(rig.Door), where + " should offer \"Disconnect\" once it is linked");
                    Use(s, rig, rig.Button, false, true, "the colonist's first use of the button for " + where);
                    Use(s, rig, rig.Button, false, false, "the colonist's second use of the button for " + where);

                    rig.Link(rig.Lever);
                    s.Check(RemoteRig.UseGizmo(rig.Button) is { Disabled: true }, "the button's \"Use\" command should be disabled again once " + where + " is linked to the lever instead");
                    s.Check(RemoteRig.UseGizmo(rig.Lever) is { Disabled: false }, "the lever's \"Use\" command should be enabled once " + where + " is linked to it");
                    Use(s, rig, rig.Lever, true, true, "the colonist's first use of the lever (ordered from the float menu) for " + where);
                    Use(s, rig, rig.Lever, true, false, "the colonist's second use of the lever (ordered from the float menu) for " + where);
                    Use(s, rig, rig.Lever, false, true, "the colonist's third use of the lever (marked with its command) for " + where);
                    Use(s, rig, rig.Lever, false, false, "the colonist's fourth use of the lever (marked with its command) for " + where);
                }
            }
            s.RequireNoLogErrors();
        }

        // An item in a doorway keeps the game's door from closing (Building_Door.BlockedOpenMomentary).
        [Scenario("remote-a-lever-turned-off-while-an-item-blocks-the-doorway-closes-the-door-once-it-is-clear", MapSize = 50, MaxSeconds = 90)]
        static void BlockedClose(ScenarioContext s) {
            foreach (var def in new[] { "PH_DoorRemoteSingle", "PH_DoorThickBlastDoor" }) {
                using (var rig = RemoteRig.Build(s, DoorFacts.RemoteOf(def), Rot4.North)) {
                    rig.Link(rig.Lever);
                    Use(s, rig, rig.Lever, true, true, "the first use of the lever for " + def);
                    var item = s.SpawnItem("Steel", 10, rig.Ring.DoorCells.First());
                    if (!rig.PressByFloatMenu(rig.Lever, out var failure)) {
                        s.Fail("the second use of the lever for " + def + " with steel in the doorway: " + failure);
                        continue;
                    }
                    s.Tick(RemoteRig.HeldTicks);
                    s.Check(rig.Door.Open, def + " should stay open while steel lies in its doorway");
                    s.Check(rig.ShowsOff(rig.Lever), "the lever should show off after its second use for " + def);
                    item.Destroy();
                    s.RunUntil(() => !rig.Door.Open, RemoteRig.CloseMaxTicks);
                    s.Check(!rig.Door.Open, def + " should close once the steel is gone from its doorway, with the lever off");
                }
            }
            s.RequireNoLogErrors();
        }

        // The second half of the Continued mod's report: "door don't stay open except if we enable hold open, but then it cannot close
        // when using the lever".
        [Scenario("remote-a-door-held-open-by-its-own-command-closes-by-its-lever", MapSize = 50, MaxSeconds = 90)]
        static void HeldByCommand(ScenarioContext s) {
            var label = "CommandToggleDoorHoldOpen".Translate().ToString();
            foreach (var def in new[] { "PH_DoorRemoteDouble", "Autodoor", "PH_DoorThickBlastDoor" }) {
                using (var rig = RemoteRig.Build(s, DoorFacts.RemoteOf(def), Rot4.North)) {
                    rig.Link(rig.Lever);
                    var hold = rig.Door.GetGizmos().OfType<Command_Toggle>().FirstOrDefault(g => g.defaultLabel == label);
                    if (hold == null || hold.Disabled) {
                        s.Fail(def + " should offer an enabled \"" + label + "\" command; commands: " + RemoteRig.GizmoLabels(rig.Door));
                        continue;
                    }
                    s.Check(!hold.isActive(), def + "'s own \"" + label + "\" should be off before the player turns it on");
                    hold.toggleAction();
                    Use(s, rig, rig.Lever, true, true, "the first use of the lever for " + def + " with its own \"" + label + "\" on");
                    Use(s, rig, rig.Lever, true, false, "the second use of the lever for " + def + " with its own \"" + label + "\" turned on before the lever was used");
                    s.Check(!hold.isActive(), def + "'s own \"" + label + "\" should show off once the lever has closed the door");
                }
            }
            s.RequireNoLogErrors();
        }

        [Scenario("remote-a-door-secured-remotely-is-forbidden-and-still-opens-and-closes-by-its-lever", MapSize = 50, MaxSeconds = 90)]
        static void Secured(ScenarioContext s) {
            foreach (var def in new[] { "PH_DoorRemoteDouble", "PH_DoorThickBlastDoor" }) {
                using (var rig = RemoteRig.Build(s, DoorFacts.RemoteOf(def), Rot4.North)) {
                    var label = "PH_RemoteDoorSecuredRemotely".Translate().ToString();
                    rig.Link(rig.Lever);
                    var secure = rig.Door.GetGizmos().OfType<Command_Toggle>().FirstOrDefault(g => g.defaultLabel == label);
                    if (secure == null || secure.Disabled) {
                        s.Fail(def + " should offer an enabled \"" + label + "\" command once linked and powered; commands: " + RemoteRig.GizmoLabels(rig.Door));
                        continue;
                    }
                    s.Check(!rig.Door.IsForbidden(Faction.OfPlayer), def + " should not be forbidden before it is secured");
                    secure.toggleAction();
                    s.Check(rig.Door.IsForbidden(Faction.OfPlayer), def + " should be forbidden to the colony once secured remotely");
                    Use(s, rig, rig.Lever, true, true, "the first use of the lever for the secured " + def);
                    Use(s, rig, rig.Lever, true, false, "the second use of the lever for the secured " + def);
                    secure.toggleAction();
                    s.Check(!rig.Door.IsForbidden(Faction.OfPlayer), def + " should not be forbidden once it is no longer secured");
                    Use(s, rig, rig.Lever, true, true, "the third use of the lever, after " + def + " is no longer secured");
                    Use(s, rig, rig.Lever, true, false, "the fourth use of the lever, after " + def + " is no longer secured");
                }
            }
            s.RequireNoLogErrors();
        }

        [Scenario("remote-ph-doorremotesingle-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void RemoteSingle(ScenarioContext s) => OpenAndClose(s, "PH_DoorRemoteSingle");

        [Scenario("remote-ph-doorremotedouble-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void RemoteDouble(ScenarioContext s) => OpenAndClose(s, "PH_DoorRemoteDouble");

        [Scenario("remote-ph-doorremotetriple-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void RemoteTriple(ScenarioContext s) => OpenAndClose(s, "PH_DoorRemoteTriple");

        [Scenario("remote-ph-doorblastsingle-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void BlastSingle(ScenarioContext s) => OpenAndClose(s, "PH_DoorBlastSingle");

        [Scenario("remote-ph-doorblastdoor-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void BlastDouble(ScenarioContext s) => OpenAndClose(s, "PH_DoorBlastDoor");

        [Scenario("remote-ph-doorthickblastdoor-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void BlastThick(ScenarioContext s) => OpenAndClose(s, "PH_DoorThickBlastDoor");

        [Scenario("remote-autodoor-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void Autodoor(ScenarioContext s) => OpenAndClose(s, "Autodoor");

        [Scenario("remote-ph-autodoordouble-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void AutodoorDouble(ScenarioContext s) => OpenAndClose(s, "PH_AutodoorDouble");

        [Scenario("remote-ph-autodoortriple-opens-and-closes-by-button-and-by-lever", MapSize = 50, MaxSeconds = 150)]
        static void AutodoorTriple(ScenarioContext s) => OpenAndClose(s, "PH_AutodoorTriple");
    }
}
