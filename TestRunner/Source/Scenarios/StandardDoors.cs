using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class StandardDoors
    {
        static readonly Walker[] AllWalkers = { Walker.Colonist, Walker.Prisoner, Walker.TameDog, Walker.TameRoamer, Walker.WildAnimal, Walker.Raider };

        static readonly Walker[] Together = { Walker.Colonist, Walker.Prisoner, Walker.WildAnimal };
        static readonly Walker[] Alone = { Walker.TameDog, Walker.TameRoamer, Walker.Raider };

        // A raider hostile to the others makes them flee, and a big roamer jams a one-cell door, so those walk one at a time.
        static List<WalkResult> RunAll(DoorRing ring, Func<IReadOnlyList<Walker>, List<WalkResult>> send) {
            var results = send(Together);
            foreach (var kind in Alone) {
                ring.Close();
                results.AddRange(send(new[] { kind }));
            }
            return results.OrderBy(r => Array.IndexOf(AllWalkers, r.Kind)).ToList();
        }

        static List<WalkResult> RunAllIn(DoorRing ring, Rot4 side) => RunAll(ring, kinds => ring.SendIn(side, kinds));

        static List<WalkResult> RunAllOut(DoorRing ring) => RunAll(ring, kinds => ring.SendOut(kinds));

        // The game's rules (Building_Door.PawnCanOpen, GenAI.MachinesLike, Pawn.FenceBlocked): the colony's own people and non-roaming
        // colony animals open its doors; a roaming colony animal only opens a door whose def lets roamers open it; a prisoner, a wild
        // animal and a raider do not open a door.
        static bool ShouldPass(Walker kind, bool roamersPass) =>
            kind == Walker.Colonist || kind == Walker.TameDog || (kind == Walker.TameRoamer && roamersPass);

        static readonly Dictionary<string, WalkResult> ControlOutcomes = new Dictionary<string, WalkResult>();

        static string Key(Rot4 facing, string side, Walker kind) => facing.ToStringHuman() + "/" + side + "/" + kind;

        static void BuildControls(ScenarioContext s) {
            ControlOutcomes.Clear();
            foreach (var facing in DoorFacts.Sides) {
                using (var control = DoorRing.BuildVanilla(s, facing)) {
                    foreach (var side in DoorFacts.Sides) {
                        control.Close();
                        foreach (var result in RunAllIn(control, side))
                            ControlOutcomes[Key(facing, side.ToStringHuman(), result.Kind)] = result;
                    }
                    control.Close();
                    foreach (var result in RunAllOut(control))
                        ControlOutcomes[Key(facing, "out", result.Kind)] = result;
                }
            }
        }

        static void Occupy(ScenarioContext s, IEnumerable<DoorFact> family) {
            foreach (var door in family) {
                foreach (var rotation in DoorFacts.Sides) {
                    var facing = rotation;
                    using (var ring = DoorRing.Build(s, door.Def, facing, rotation, door.Stuff)) {
                        var what = door.Def + " built facing " + facing.ToStringHuman() + " with rotation " + rotation.ToStringHuman();
                        var expected = DoorFacts.ExpectedRotation(door, facing, rotation);
                        s.AreEqual(expected.ToStringHuman(), ring.ActualRotation.ToStringHuman(), "the rotation of " + what);
                        // A door that cannot face south turns north but keeps the cells the game reserved for it at the rotation it was spawned with.
                        s.AreEqual(DoorFacts.Footprint(door.Width, rotation), ring.DoorOffsets(), "the cells (offsets from the placement cell) held by " + what);
                        ring.Close();
                        s.Check(!ring.Door.Open, "the door " + what + " should be closed at rest");
                        var walk = ring.SendIn(facing, new[] { Walker.Colonist }).Single();
                        Console.WriteLine("DOORRUN occupy " + what + ": " + walk);
                        s.Check(walk.ReachableWithoutBashing, "a colonist should have a path through " + what);
                        s.Check(walk.StandsAtDestination, "a colonist should end standing at its destination " + walk.Destination + " after walking through " + what + ": " + walk);
                        s.Check(walk.DoorOpenWhileAtDoor, "the door " + what + " should be open while the colonist is at it");
                        ring.Close();
                        s.Check(!ring.Door.Open, "the door " + what + " should close again after the colonist has passed");
                    }
                }
            }
            s.RequireNoLogErrors();
        }

        [Scenario("doors-double-and-triple-occupy-their-cells-and-a-colonist-walks-through", MapSize = 50, MaxSeconds = 150)]
        static void OccupyDoubleTriple(ScenarioContext s) => Occupy(s, DoorFacts.Family("PH_DoorDouble", "PH_DoorTriple", "PH_GateDoubleThick"));

        [Scenario("doors-curtains-and-jail-door-occupy-their-cells-and-a-colonist-walks-through", MapSize = 50, MaxSeconds = 150)]
        static void OccupyCurtains(ScenarioContext s) => Occupy(s, DoorFacts.Family("HeronCurtainTribal", "HeronCurtainTribalDouble", "HeronCurtainTribalTriple", "PH_DoorJail"));

        [Scenario("doors-autodoors-occupy-their-cells-and-a-colonist-walks-through", MapSize = 50, MaxSeconds = 150)]
        static void OccupyAutodoors(ScenarioContext s) => Occupy(s, DoorFacts.Family("PH_AutodoorDouble", "PH_AutodoorTriple", "Autodoor"));

        static void CheckRun(ScenarioContext s, DoorRing ring, DoorFact door, Rot4 facing, string side, WalkResult walk, ref int runs) {
            runs++;
            var inbound = side != "out";
            var what = door.Def + " facing " + facing.ToStringHuman() + (inbound ? " from " + side : " from inside") + " " + walk.Kind;
            Console.WriteLine("DOORRUN sweep " + what + ": " + walk);
            var passes = ShouldPass(walk.Kind, door.RoamersPass);
            s.AreEqual(passes, walk.ReachableWithoutBashing, "path exists without bashing for " + what);
            s.AreEqual(passes || walk.Kind == Walker.Raider, walk.ReachableBashing, "path exists when bashing doors is allowed for " + what);
            s.AreEqual(passes, walk.StandsAtDestination, "the pawn stands at its destination for " + what + ": " + walk);
            var control = ControlOutcomes[Key(facing, side, walk.Kind)];
            if (!(walk.Kind == Walker.TameRoamer && door.RoamersPass)) {
                s.AreEqual(control.ReachableWithoutBashing, walk.ReachableWithoutBashing, "path without bashing compared with the game's own door for " + what);
                s.AreEqual(control.ReachableBashing, walk.ReachableBashing, "path with bashing compared with the game's own door for " + what);
                s.AreEqual(control.StandsAtDestination, walk.StandsAtDestination, "arrival compared with the game's own door for " + what);
            }
            if (passes) s.Check(walk.DoorOpenWhileAtDoor, "the door should be open while " + walk.Kind + " is at it for " + what);
            else if (inbound) s.Check(!ring.Interior.Contains(walk.End) && !ring.DoorCells.Contains(walk.End), "a blocked pawn stays out of the room and out of the door cells for " + what + ": " + walk);
            else s.Check(ring.Interior.Contains(walk.End), "a blocked pawn stays inside the room for " + what + ": " + walk);
        }

        static void Sweep(ScenarioContext s, IEnumerable<DoorFact> family) {
            Console.WriteLine("DOORRUN sweep raiders from " + DoorRing.HostileFaction().def.defName);
            BuildControls(s);
            foreach (var pair in ControlOutcomes) {
                var parts = pair.Key.Split('/');
                var kind = (Walker)Enum.Parse(typeof(Walker), parts[2]);
                s.AreEqual(ShouldPass(kind, false), pair.Value.StandsAtDestination, "the game's own one-cell door, facing " + parts[0] + ", " + parts[1] + ", " + kind + " (the control: the rule used below must hold for it)");
            }
            var runs = 0;
            foreach (var door in family) {
                foreach (var rotation in DoorFacts.Sides) {
                    var facing = rotation;
                    using (var ring = DoorRing.Build(s, door.Def, facing, rotation, door.Stuff)) {
                        foreach (var side in DoorFacts.Sides) {
                            ring.Close();
                            foreach (var walk in RunAllIn(ring, side))
                                CheckRun(s, ring, door, facing, side.ToStringHuman(), walk, ref runs);
                        }
                        ring.Close();
                        foreach (var walk in RunAllOut(ring))
                            CheckRun(s, ring, door, facing, "out", walk, ref runs);
                    }
                }
            }
            s.Metric("runs", runs);
            s.RequireNoLogErrors();
        }

        [Scenario("doors-sweep-ph-doordouble-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepPHDoorDouble(ScenarioContext s) => Sweep(s, DoorFacts.Family("PH_DoorDouble"));

        [Scenario("doors-sweep-ph-doortriple-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepPHDoorTriple(ScenarioContext s) => Sweep(s, DoorFacts.Family("PH_DoorTriple"));

        [Scenario("doors-sweep-ph-autodoordouble-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepPHAutodoorDouble(ScenarioContext s) => Sweep(s, DoorFacts.Family("PH_AutodoorDouble"));

        [Scenario("doors-sweep-ph-autodoortriple-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepPHAutodoorTriple(ScenarioContext s) => Sweep(s, DoorFacts.Family("PH_AutodoorTriple"));

        [Scenario("doors-sweep-ph-doorjail-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepPHDoorJail(ScenarioContext s) => Sweep(s, DoorFacts.Family("PH_DoorJail"));

        [Scenario("doors-sweep-heroncurtaintribal-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepHeronCurtainTribal(ScenarioContext s) => Sweep(s, DoorFacts.Family("HeronCurtainTribal"));

        [Scenario("doors-sweep-heroncurtaintribaldouble-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepHeronCurtainTribalDouble(ScenarioContext s) => Sweep(s, DoorFacts.Family("HeronCurtainTribalDouble"));

        [Scenario("doors-sweep-heroncurtaintribaltriple-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepHeronCurtainTribalTriple(ScenarioContext s) => Sweep(s, DoorFacts.Family("HeronCurtainTribalTriple"));

        [Scenario("doors-sweep-ph-gatedoublethick-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepPHGateDoubleThick(ScenarioContext s) => Sweep(s, DoorFacts.Family("PH_GateDoubleThick"));

        [Scenario("doors-sweep-autodoor-lets-through-or-blocks-by-type-from-every-side-and-rotation", MapSize = 50, MaxSeconds = 170)]
        static void SweepAutodoor(ScenarioContext s) => Sweep(s, DoorFacts.Family("Autodoor"));
    }
}
