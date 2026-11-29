using System;
using System.Linq;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class Containment
    {
        const string Anomaly = "ludeon.rimworld.anomaly";
        // Building_Door.ContainmentBreached: a door open for 600 ticks counts as forced open; 100 ticks of margin.
        const int BreachTicks = 700;

        sealed class Reading
        {
            public string Def;
            public int DoorHitPoints;
            public int SecondDoorHitPoints;
            public float Strength;
            public string Explanation;
        }

        static Reading Measure(ScenarioContext s, string defName, Rot4 facing, Func<ScenarioContext, DoorRing, Building_Door> arrange = null) {
            var door = defName == "Door" ? null : DoorFacts.RemoteOf(defName);
            using (var ring = door == null ? DoorRing.BuildVanilla(s, facing) : DoorRing.Build(s, defName, facing, DoorFacts.PlacedRotation(door, facing), door.Stuff)) {
                var roofed = ring.Interior.ExpandedBy(ring.Thickness).Cells.ToList();
                foreach (var cell in roofed)
                    s.Map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
                try {
                    return Read(s, ring, defName, arrange);
                }
                finally {
                    foreach (var cell in roofed)
                        s.Map.roofGrid.SetRoof(cell, null);
                }
            }
        }

        static Reading Read(ScenarioContext s, DoorRing ring, string defName, Func<ScenarioContext, DoorRing, Building_Door> arrange) {
            var platform = ring.Track(s.SpawnBuilding("HoldingPlatform", ring.Center));
            ring.Close();
            var second = arrange?.Invoke(s, ring);
            s.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
            s.Check(ring.Door.HitPoints == ring.Door.MaxHitPoints && ring.Walls.All(w => w.Destroyed || w.HitPoints == w.MaxHitPoints), defName + " and its walls should be undamaged");
            if (platform.GetRoom() != ring.Center.GetRoom(s.Map)) throw new ScenarioFailure("the holding platform should stand in the room closed by " + defName);
            var request = StatRequest.For(platform);
            return new Reading {
                Def = defName,
                DoorHitPoints = ring.Door.HitPoints,
                SecondDoorHitPoints = second?.HitPoints ?? 0,
                Strength = platform.GetStatValue(StatDefOf.ContainmentStrength),
                Explanation = StatDefOf.ContainmentStrength.Worker.GetExplanationUnfinalized(request, ToStringNumberSense.Absolute),
            };
        }

        static Building_Door AddGameDoorAtTheBack(ScenarioContext s, DoorRing ring) {
            var back = ring.Facing.Opposite;
            var inner = ring.Center + back.FacingCell * (DoorRing.InteriorHalf + 1);
            var outer = inner + back.FacingCell * (ring.Thickness - 1);
            foreach (var wall in ring.Walls.Where(w => w.Position == inner || w.Position == outer).ToList())
                wall.Destroy();
            var door = ring.Track(s.SpawnBuilding("Door", inner)) as Building_Door ?? throw new ScenarioFailure("the game's Door did not spawn as a door");
            ring.Close();
            return door;
        }

        static Building_Door HoldOpenUntilBreached(ScenarioContext s, DoorRing ring) {
            var label = "CommandToggleDoorHoldOpen".Translate().ToString();
            var hold = ring.Door.GetGizmos().OfType<Command_Toggle>().FirstOrDefault(g => g.defaultLabel == label)
                ?? throw new ScenarioFailure(ring.DefName + " shows no \"" + label + "\" command");
            hold.toggleAction();
            ring.Door.StartManualOpenBy(null);
            s.Tick(BreachTicks);
            if (!ring.Door.Open) throw new ScenarioFailure(ring.DefName + " should be held open by its own \"" + label + "\" command");
            return null;
        }

        static string DoorLine(float average) => "Stat_ContainmentStrength_AverageDoorHp".Translate() + ": " + average.ToString("F2");

        static string BreachLine => DoorLine(0f) + " (" + "Stat_ContainmentStrength_DoorForcedOpen".Translate() + ")";

        static string Lines(Reading r) => r.Def + " (" + r.DoorHitPoints + " HP" + (r.SecondDoorHitPoints > 0 ? " and a game door of " + r.SecondDoorHitPoints + " HP" : "") + ") strength " + r.Strength.ToString("F2") + ": " + r.Explanation.Replace("\n", " | ");

        static void RequireAnomaly() {
            if (!ModsConfig.AnomalyActive)
                throw new ScenarioFailure("this scenario needs Anomaly: run it with --mod " + Anomaly + " (run-all gives it that launch)");
        }

        // The game scores a containment room's doors as their average hit points divided by 5 (StatWorker_ContainmentStrength),
        // shown on the holding platform's stat card as "Average door HP", and as 0 with "door open" once a door is held open 600 ticks.
        [Scenario("anomaly-the-thick-blast-door-counts-in-the-containment-strength-of-its-room", MapSize = 50, MaxSeconds = 120, Mods = Anomaly)]
        static void ThickBlastDoorCounts(ScenarioContext s) {
            RequireAnomaly();
            foreach (var facing in DoorFacts.Sides) {
                var control = Measure(s, "Door", facing);
                var blast = Measure(s, "PH_DoorBlastDoor", facing);
                var thick = Measure(s, "PH_DoorThickBlastDoor", facing);
                var where = " in the wall facing " + facing.ToStringHuman();
                foreach (var r in new[] { control, blast, thick }) Console.WriteLine("DOORRUN containment" + where + ": " + Lines(r));
                s.Check(control.Explanation.Contains(DoorLine(control.DoorHitPoints / 5f)), "the game's own door" + where + " should count with its hit points / 5: " + Lines(control));
                s.AreEqual(DoorFacts.RemoteOf("PH_DoorBlastDoor").HitPoints, blast.DoorHitPoints, "the hit points of the steel blast door (2x1)" + where);
                s.AreEqual(DoorFacts.RemoteOf("PH_DoorThickBlastDoor").HitPoints, thick.DoorHitPoints, "the hit points of the steel thick blast door (3x2)" + where);
                s.Check(blast.Explanation.Contains(DoorLine(200f)), "the blast door (2x1) of 1000 HP" + where + " should count as 200.00: " + Lines(blast));
                s.Check(thick.Explanation.Contains(DoorLine(400f)), "the thick blast door (3x2) of 2000 HP" + where + " should count as 400.00: " + Lines(thick));
                s.Check(thick.Strength > blast.Strength, "the room behind the thick blast door" + where + " should hold more than the room behind the 2x1 blast door: " + Lines(thick) + " || " + Lines(blast));
            }
            foreach (var facing in new[] { Rot4.North, Rot4.East }) {
                var where = " in the wall facing " + facing.ToStringHuman();
                var both = Measure(s, "PH_DoorThickBlastDoor", facing, AddGameDoorAtTheBack);
                Console.WriteLine("DOORRUN containment two doors" + where + ": " + Lines(both));
                s.AreEqual(2000, both.DoorHitPoints, "the hit points of the thick blast door" + where);
                // Two doors: (2000 + the game door's hit points) / 2 doors / 5; with the wooden game door of 104 HP, (2000 + 104) / 2 / 5 = 210.40.
                var average = (2000 + both.SecondDoorHitPoints) / 2f / 5f;
                s.Check(both.SecondDoorHitPoints > 0 && both.Explanation.Contains(DoorLine(average)),
                    "a room with the thick blast door" + where + " and the game's own door should average the two: (2000 + " + both.SecondDoorHitPoints + ") / 2 / 5 = " + average.ToString("F2") + ": " + Lines(both));

                var controlOpen = Measure(s, "Door", facing, HoldOpenUntilBreached);
                var thickOpen = Measure(s, "PH_DoorThickBlastDoor", facing, HoldOpenUntilBreached);
                foreach (var r in new[] { controlOpen, thickOpen }) Console.WriteLine("DOORRUN containment held open" + where + ": " + Lines(r));
                s.Check(controlOpen.Explanation.Contains(BreachLine), "the game's own door held open " + BreachTicks + " ticks" + where + " should show \"" + BreachLine + "\": " + Lines(controlOpen));
                s.Check(thickOpen.Explanation.Contains(BreachLine), "the thick blast door held open " + BreachTicks + " ticks" + where + " should show \"" + BreachLine + "\": " + Lines(thickOpen));
            }
            s.RequireNoLogErrors();
        }
    }
}
