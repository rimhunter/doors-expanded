using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class GravshipDoors
    {
        // The Continued mod's report: "if you rotate the ship when landing the double blast doors move a block or two away". The ship carries
        // the 3x2 and the 2x1 blast doors and the gate (they cannot face south), the double door, and as controls the game's own one-cell
        // door and its own two-cell door, each in a closed ring of walls.
        static readonly (string Def, string Stuff)[] RotationShip = {
            ("PH_DoorThickBlastDoor", "Steel"), ("PH_DoorBlastDoor", "Steel"), ("PH_GateDoubleThick", "WoodLog"),
            ("PH_DoorThickBlastDoor", "Steel"), ("PH_DoorDouble", "Steel"),
            ("OrnateDoor", "Steel"), ("Door", null), ("PH_DoorBlastDoor", "Steel"),
        };

        static readonly (string Def, string Stuff)[] ShipOne = {
            ("PH_DoorDouble", "Steel"), ("PH_DoorTriple", "Steel"), ("PH_AutodoorDouble", "Steel"), ("PH_AutodoorTriple", "Steel"),
            ("PH_DoorJail", "Steel"), ("HeronCurtainTribal", "Cloth"), ("HeronCurtainTribalDouble", "Cloth"), ("HeronCurtainTribalTriple", "Cloth"),
        };

        static readonly (string Def, string Stuff)[] ShipTwo = {
            ("PH_GateDoubleThick", "WoodLog"), ("Autodoor", "Steel"), ("PH_DoorRemoteSingle", "Steel"), ("PH_DoorRemoteDouble", "Steel"),
            ("PH_DoorRemoteTriple", "Steel"), ("PH_DoorBlastSingle", "Steel"), ("PH_DoorBlastDoor", "Steel"), ("PH_DoorThickBlastDoor", "Steel"),
        };

        // The cells of each door at a rotation, offsets from its placement cell, from DoorFacts (worked by hand) and the original's 1.5 sizes;
        // the game's own OrnateDoor is 2x1 and Door 1x1 (Core Buildings_Structure.xml).
        static string Footprint(string def, Rot4 rotation) {
            if (def == "PH_DoorThickBlastDoor") return DoorFacts.ThickFootprint(rotation);
            if (def == "OrnateDoor") return DoorFacts.Footprint(2, rotation);
            if (def == "Door") return "0,0";
            return DoorFacts.Footprint(DoorFacts.All.Concat(DoorFacts.Remote).First(f => f.Def == def).Width, rotation);
        }

        static void CheckBuilt(ScenarioContext s, GravshipRig rig) {
            foreach (var d in rig.Doors) {
                var placed = d.Ring.ActualRotation;
                if (d.Def != "Door")
                    s.AreEqual(Footprint(d.Def, placed), d.Ring.DoorOffsets(), "the cells of " + d.What + " on the ship before the launch (offsets from its placement cell)");
                s.AreEqual("", DoorRing.Offsets(d.Ring.Holes(), d.Ring.Center), "cells with no wall and no door in the ring of " + d.What + " before the launch");
            }
        }

        static void Land(ScenarioContext s, GravshipRig rig, Rot4 turn) {
            CheckBuilt(s, rig);
            rig.LaunchAndLand(turn);
            foreach (var d in rig.Doors)
                Console.WriteLine("DOORRUN gravship turned " + turn.ToStringHuman() + " " + d.What + ": rotation " + d.Ring.Door.Rotation.ToStringHuman() + " cells " + d.Ring.DoorOffsets() +
                    " (before " + d.RotationBefore.ToStringHuman() + ")");
            foreach (var failure in rig.CheckLanded(turn)) s.Fail(failure);
        }

        [Scenario("gravship-multi-cell-doors-turn-with-a-landing-gravship-and-leave-no-cell-behind", MapSize = 60, MaxSeconds = 150, Mods = GravshipRig.Odyssey)]
        static void Rotation(ScenarioContext s) {
            GravshipRig.RequireOdyssey();
            foreach (var turn in DoorFacts.Sides) {
                using (var rig = GravshipRig.Build(s, RotationShip)) {
                    rig.AddBlueprint("PH_DoorThickBlastDoor", new IntVec3(3, 0, -4), "Steel");
                    rig.AddBlueprint("PH_DoorBlastDoor", new IntVec3(-4, 0, 1), "Steel");
                    var cells = rig.Blueprints.Select(b => string.Join(" ", b.Blueprint.OccupiedRect().Cells.OrderBy(c => c.x).ThenBy(c => c.z).Select(c => (c.x - rig.EngineCell.x) + "," + (c.z - rig.EngineCell.z)))).ToList();
                    s.AreEqual("2,-4 2,-3 3,-4 3,-3 4,-4 4,-3", cells[0], "the cells of the 3x2 blast door's blueprint on the deck before the launch (offsets from the engine)");
                    s.AreEqual("-4,1 -3,1", cells[1], "the cells of the 2x1 blast door's blueprint on the deck before the launch (offsets from the engine)");
                    Land(s, rig, turn);
                }
            }
            s.RequireNoLogErrors();
        }

        static void WalkThrough(ScenarioContext s, DoorRing ring, string what) {
            ring.Close();
            s.Check(!ring.Door.Open, what + " should be closed before the colonist comes");
            var walk = ring.SendIn(ring.Facing, new[] { Walker.Colonist }).Single();
            Console.WriteLine("DOORRUN walk " + what + ": " + walk);
            s.Check(walk.ReachableWithoutBashing, "a colonist should have a path through " + what);
            s.Check(walk.StandsAtDestination, "a colonist should end standing at its destination " + walk.Destination + " inside the ring after walking through " + what + ": " + walk);
            s.Check(walk.DoorOpenWhileAtDoor, what + " should be open while the colonist is at it");
            ring.Close();
            s.Check(!ring.Door.Open, what + " should close again after the colonist has passed");
        }

        static void OnShip(ScenarioContext s, (string Def, string Stuff)[] doors, Rot4 turn) {
            using (var rig = GravshipRig.Build(s, doors)) {
                Land(s, rig, turn);
                foreach (var d in rig.Doors.Where(d => d.Ring.Door.Spawned))
                    WalkThrough(s, d.Ring, d.What + " on the gravship landed turned " + turn.ToStringHuman());
            }
        }

        static void OnSurface(ScenarioContext s, (string Def, string Stuff)[] doors) {
            foreach (var (def, stuff) in doors) {
                using (var ring = DoorRing.Build(s, def, Rot4.North, Rot4.North, stuff)) {
                    s.AreEqual(Footprint(def, Rot4.North), ring.DoorOffsets(), "the cells of " + def + " built on the planet surface facing north");
                    WalkThrough(s, ring, def + " on the planet surface");
                }
            }
        }

        [Scenario("gravship-every-door-type-opens-for-a-colonist-on-a-landed-gravship-and-on-the-planet-surface", MapSize = 60, MaxSeconds = 170, Mods = GravshipRig.Odyssey)]
        static void EveryDoor(ScenarioContext s) {
            GravshipRig.RequireOdyssey();
            OnShip(s, ShipOne, Rot4.East);
            OnShip(s, ShipTwo, Rot4.South);
            OnSurface(s, ShipOne);
            OnSurface(s, ShipTwo);
            s.RequireNoLogErrors();
        }
    }
}
