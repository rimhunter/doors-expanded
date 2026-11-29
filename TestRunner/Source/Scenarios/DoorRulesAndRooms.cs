using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class DoorRulesAndRooms
    {
        static string Offsets(DoorRing ring, string footprint) {
            var shift = ring.Placement - ring.Center;
            return DoorFacts.Sorted(string.Join(" ", footprint.Split(' ').Select(c => c.Split(',')).Select(a => (int.Parse(a[0]) + shift.x) + "," + (int.Parse(a[1]) + shift.z))));
        }

        static string Joined(IEnumerable<string> doorRooms) => DoorFacts.Sorted(string.Join(" ", doorRooms));

        [Scenario("doors-rooms-closed-with-a-large-door-form-the-rooms-a-one-cell-door-forms", MapSize = 50, MaxSeconds = 120)]
        static void Rooms(ScenarioContext s) {
            var controls = new Dictionary<Rot4, RoomReading>();
            foreach (var facing in DoorFacts.Sides) {
                using (var control = DoorRing.BuildVanilla(s, facing)) {
                    control.Close();
                    var reading = control.ReadRooms();
                    controls[facing] = reading;
                    Console.WriteLine("DOORRUN rooms control Door facing " + facing.ToStringHuman() + ": " + reading);
                    s.AreEqual(25, reading.InteriorCells.Split(' ').Length, "the one-cell door control, facing " + facing.ToStringHuman() + ", should close a room of the 25 interior cells");
                    s.Check(reading.InteriorIsProperRoom, "the one-cell door control should close a proper room, facing " + facing.ToStringHuman());
                    s.Check(!reading.InteriorIsOutdoors, "the room closed by the one-cell door control should not be outdoors, facing " + facing.ToStringHuman());
                    s.AreEqual(1, reading.DoorRooms.Count, "the one-cell door control has one doorway room, facing " + facing.ToStringHuman());
                    s.AreEqual(Offsets(control, "0,0"), Joined(reading.DoorRooms), "the doorway room of the one-cell door control facing " + facing.ToStringHuman());
                }
            }
            var ornate = new Dictionary<Rot4, RoomReading>();
            foreach (var facing in DoorFacts.Sides) {
                using (var ring = DoorRing.Build(s, "OrnateDoor", facing, facing, "Steel")) {
                    ring.Close();
                    ornate[facing] = ring.ReadRooms();
                    Console.WriteLine("DOORRUN rooms the game's own two-cell door facing " + facing.ToStringHuman() + ": " + ornate[facing]);
                    s.AreEqual(2, ornate[facing].DoorRooms.Count, "the game's own two-cell door has one doorway room per cell, facing " + facing.ToStringHuman());
                }
            }
            foreach (var door in DoorFacts.Large) {
                foreach (var facing in DoorFacts.Sides) {
                    using (var ring = DoorRing.Build(s, door.Def, facing, facing, door.Stuff)) {
                        ring.Close();
                        var reading = ring.ReadRooms();
                        var control = controls[facing];
                        var what = door.Def + " facing " + facing.ToStringHuman();
                        Console.WriteLine("DOORRUN rooms " + what + ": " + reading);
                        s.AreEqual(control.InteriorCells, reading.InteriorCells, "the cells of the closed room for " + what + " compared with the one-cell door");
                        s.AreEqual(25, reading.InteriorCells.Split(' ').Length, "the closed room of " + what + " should hold the 25 interior cells");
                        s.Check(reading.InteriorIsProperRoom, "the room closed with " + what + " should be a proper room");
                        s.Check(!reading.InteriorIsOutdoors, "the room closed with " + what + " should not be outdoors");
                        s.AreEqual(control.InteriorRegions, reading.InteriorRegions, "the region count of the closed room for " + what + " compared with the one-cell door");
                        s.Check(reading.DoorRoomIsDoorway, "the door cells of " + what + " should be doorway rooms");
                        s.AreEqual(door.Width, reading.DoorRooms.Count, "the number of doorway rooms of " + what + " (one per door cell, as for the one-cell door and the game's own two-cell door)");
                        s.Check(!reading.DoorCellsShareARoom, "the door cells of " + what + " should not share one room");
                        s.AreEqual(Offsets(ring, DoorFacts.Footprint(door.Width, facing)), Joined(reading.DoorRooms), "the cells of the doorway rooms of " + what);
                        s.AreEqual(control.AllRooms - 1 + door.Width, reading.AllRooms, "the number of rooms on the map for " + what + " (the one-cell door's count with its one doorway room replaced by one per cell)");
                        s.AreEqual(control.DistinctRoomsAroundTheRing - 1 + door.Width, reading.DistinctRoomsAroundTheRing, "the distinct rooms around the ring for " + what);
                        s.Check(!reading.InteriorIsOutsideRoom, "the closed room of " + what + " should not be the room outside");
                        if (door.Width == 2) {
                            s.AreEqual(ornate[facing].AllRooms, reading.AllRooms, "the number of rooms on the map for " + what + " compared with the game's own two-cell door");
                            s.AreEqual(ornate[facing].DoorRooms.Count, reading.DoorRooms.Count, "the number of doorway rooms for " + what + " compared with the game's own two-cell door");
                            s.AreEqual(ornate[facing].InteriorCells, reading.InteriorCells, "the closed room's cells for " + what + " compared with the game's own two-cell door");
                        }
                    }
                }
            }
            s.RequireNoLogErrors();
        }

        [Scenario("doors-a-large-door-without-its-end-walls-is-stuck-open", MapSize = 50)]
        static void StuckOpen(ScenarioContext s) {
            foreach (var def in new[] { "PH_DoorDouble", "PH_DoorTriple" }) {
                using (var ring = DoorRing.Build(s, def, Rot4.North, Rot4.North, "Steel")) {
                    ring.Close();
                    s.Check(!ring.Door.Open, def + " with both end walls should be closed at rest");
                    s.Check(!ring.Door.FreePassage, def + " with both end walls should not give free passage at rest");
                    ring.Door.StartManualOpenBy(null);
                    s.Check(ring.Door.Open, def + " should be open right after it is opened by hand");
                    ring.Close();
                    s.Check(!ring.Door.Open, def + " with both end walls should close again after it was opened by hand");
                    var wall = (ring.DoorCells.First() + IntVec3.West).GetThingList(s.Map).First(t => t.def.defName == "Wall");
                    wall.Destroy();
                    ring.Door.StartManualOpenBy(null);
                    ring.Close();
                    s.Check(ring.Door.Open, def + " without its end wall should be stuck open");
                    s.Check(ring.Door.FreePassage, def + " without its end wall should give free passage");
                }
            }
            s.RequireNoLogErrors();
        }

        static readonly FieldInfo PlacingRot = typeof(Designator_Place).GetField("placingRot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        static Designator_Build DesignatorFor(string defName, Rot4 rot, string stuff) {
            var designator = new Designator_Build(ScenarioContext.Def(defName));
            designator.SetStuffDef(ScenarioContext.Def(stuff));
            PlacingRot.SetValue(designator, rot);
            return designator;
        }

        static AcceptanceReport PlacementReport(string defName, IntVec3 cell, Rot4 rot, string stuff) => DesignatorFor(defName, rot, stuff).CanDesignateCell(cell);

        static void WallRow(ScenarioContext s, int z) {
            for (var x = -6; x <= 6; x++) s.SpawnBuilding("Wall", s.Cell(x, z), "Steel");
        }

        static string Show(AcceptanceReport r) => r.Accepted ? "accepted" : "refused: " + r.Reason;

        [Scenario("doors-placement-over-another-building-is-refused-by-the-games-placement-check", MapSize = 50)]
        static void PlacementOverABuilding(ScenarioContext s) {
            DoorRing.ShowMap(s);
            DoorRing.PlainSoil(s, CellRect.CenteredOn(s.Center, 8));
            var occupied = "SpaceAlreadyOccupied".Translate().ToString();
            var placement = s.Cell(0, 3);
            WallRow(s, 3);
            s.AreEqual("accepted", Show(PlacementReport("PH_DoorDouble", placement, Rot4.North, "Steel")), "a double door over two wall cells with a wall at each end");
            s.AreEqual("accepted", Show(PlacementReport("OrnateDoor", placement, Rot4.North, "Steel")), "the game's own two-cell door over the same two wall cells");

            s.Map.thingGrid.ThingsListAt(s.Cell(1, 3)).First(t => t.def.defName == "Wall").Destroy();
            s.SpawnBuilding("Shelf", s.Cell(1, 3));
            var expected = "refused: " + occupied;
            s.AreEqual(expected, Show(PlacementReport("PH_DoorDouble", placement, Rot4.North, "Steel")), "a double door over a wall cell and a shelf");
            s.AreEqual(expected, Show(PlacementReport("PH_DoorTriple", s.Cell(1, 3), Rot4.North, "Steel")), "a triple door over a shelf and walls");
            s.AreEqual(expected, Show(PlacementReport("HeronCurtainTribalDouble", placement, Rot4.North, "Cloth")), "a double curtain over a wall cell and a shelf");
            s.AreEqual(expected, Show(PlacementReport("PH_GateDoubleThick", placement, Rot4.North, "WoodLog")), "a gate over a wall cell and a shelf");
            s.AreEqual(expected, Show(PlacementReport("OrnateDoor", placement, Rot4.North, "Steel")), "the game's own two-cell door over a wall cell and a shelf");
            s.RequireNoLogErrors();
        }

        [Scenario("doors-placement-over-a-wall-and-an-empty-cell-with-both-end-walls-is-accepted-like-the-games-own-large-door", MapSize = 50)]
        static void PlacementOverHalfAWall(ScenarioContext s) {
            DoorRing.ShowMap(s);
            DoorRing.PlainSoil(s, CellRect.CenteredOn(s.Center, 8));
            var placement = s.Cell(0, 3);
            WallRow(s, 3);
            s.Map.thingGrid.ThingsListAt(s.Cell(1, 3)).First(t => t.def.defName == "Wall").Destroy();
            var game = Show(PlacementReport("OrnateDoor", placement, Rot4.North, "Steel"));
            Console.WriteLine("DOORRUN placement the game's own two-cell door over a wall cell and an empty cell, both end walls present: " + game);
            s.AreEqual("accepted", game, "the game's own two-cell door over a wall cell and an empty cell with both end walls present");
            foreach (var pair in new[] { ("PH_DoorDouble", "Steel"), ("PH_AutodoorDouble", "Steel"), ("HeronCurtainTribalDouble", "Cloth"), ("PH_GateDoubleThick", "WoodLog") }) {
                var report = Show(PlacementReport(pair.Item1, placement, Rot4.North, pair.Item2));
                Console.WriteLine("DOORRUN placement " + pair.Item1 + " over a wall cell and an empty cell, both end walls present: " + report);
                s.AreEqual(game, report, pair.Item1 + " over a wall cell and an empty cell, compared with the game's own two-cell door");
            }
            s.RequireNoLogErrors();
        }

        static readonly FieldInfo LiveMessages = typeof(Messages).GetField("liveMessages", BindingFlags.Static | BindingFlags.NonPublic);

        static List<string> MessagesNow() => ((List<Message>)LiveMessages.GetValue(null)).Select(m => m.text).ToList();

        static List<string> PlaceByDesignator(string defName, IntVec3 cell, string stuff) {
            var before = MessagesNow().Count;
            DesignatorFor(defName, Rot4.North, stuff).DesignateSingleCell(cell);
            return MessagesNow().Skip(before).ToList();
        }

        [Scenario("doors-placing-a-large-door-without-an-end-wall-warns-for-the-games-own-large-door-only", MapSize = 50)]
        static void PlacementWithoutAnEndWall(ScenarioContext s) {
            DoorRing.ShowMap(s);
            DoorRing.PlainSoil(s, CellRect.CenteredOn(s.Center, 8));
            WallRow(s, 3);
            WallRow(s, -3);
            s.Map.thingGrid.ThingsListAt(s.Cell(2, 3)).First(t => t.def.defName == "Wall").Destroy();
            s.Map.thingGrid.ThingsListAt(s.Cell(2, -3)).First(t => t.def.defName == "Wall").Destroy();
            var ornate = ScenarioContext.Def("OrnateDoor");
            var warning = "MessageBuildingRequiresAdjacentWalls".Translate(ornate).CapitalizeFirst().ToString();
            var gameOwn = PlaceByDesignator("OrnateDoor", s.Cell(0, 3), "Steel");
            Console.WriteLine("DOORRUN placement messages after placing the game's own two-cell door without an end wall: " + string.Join(" | ", gameOwn));
            s.Check(gameOwn.Contains(warning), "placing the game's own two-cell door without an end wall should warn: " + warning + "; the messages are: " + string.Join(" | ", gameOwn));
            var ours = PlaceByDesignator("PH_DoorDouble", s.Cell(0, -3), "Steel");
            Console.WriteLine("DOORRUN placement messages after placing PH_DoorDouble without an end wall: " + string.Join(" | ", ours));
            s.Check(!ours.Any(m => m.Contains("walls")), "PH_DoorDouble keeps the original's behavior and gives no adjacent-wall warning; the messages are: " + string.Join(" | ", ours));
            s.RequireNoLogErrors();
        }

        static IEnumerable<Designator_Build> MenuEntries(ThingDef def) =>
            def.designationCategory.AllResolvedDesignators.OfType<Designator_Build>().Where(d => d.PlacingDef == def);

        sealed class Unlock
        {
            public string Project;
            public string[] Doors;
            public string[] Tags;
            public string Bench;
            public TechLevel Level;
        }

        // Literals recorded from the original's 1.5 defs (tag original-1.5, Defs/ResearchProjectDefs/Heron_ResearchProjects.xml and
        // Heron_ResearchTab.xml; the tab label is def text, the original ships no translation of it) and the vanilla Autodoors project.
        static readonly Unlock[] Unlocks = {
            new Unlock { Project = "ProjectHeron_Curtains", Doors = new[] { "HeronCurtainTribal", "HeronCurtainTribalDouble", "HeronCurtainTribalTriple" }, Tags = new[] { "ClassicStart", "TribalStart" }, Level = TechLevel.Neolithic },
            new Unlock { Project = "ProjectHeron_PrisonDoors", Doors = new[] { "PH_DoorJail" }, Tags = new string[0], Level = TechLevel.Medieval },
            new Unlock { Project = "ProjectHeron_Gates", Doors = new[] { "PH_GateDoubleThick" }, Tags = new[] { "ClassicStart" }, Level = TechLevel.Neolithic },
            new Unlock { Project = "ProjectHeron_RemoteDoors", Doors = new[] { "PH_DoorRemoteSingle", "PH_DoorRemoteDouble", "PH_DoorRemoteTriple", "PH_DoorButton", "PH_DoorLever" }, Tags = new string[0], Level = TechLevel.Industrial },
            new Unlock { Project = "ProjectHeron_BlastDoors", Doors = new[] { "PH_DoorBlastSingle", "PH_DoorBlastDoor", "PH_DoorThickBlastDoor" }, Tags = new string[0], Bench = "HiTechResearchBench", Level = TechLevel.Industrial },
            new Unlock { Project = "Autodoors", Doors = new[] { "PH_AutodoorDouble", "PH_AutodoorTriple" } },
        };

        [Scenario("doors-research-projects-and-tab-keep-their-names-and-unlock-the-doors-in-the-build-menu", MapSize = 40)]
        static void Research(ScenarioContext s) {
            var tab = DefDatabase<ResearchTabDef>.GetNamedSilentFail("Heron_ResearchTab");
            s.Check(tab != null, "the research tab Heron_ResearchTab should exist");
            s.AreEqual("Doors Research", tab?.label, "the label of the research tab Heron_ResearchTab (the original's def text)");
            var startFinished = Unlocks.Where(u => u.Tags != null).ToDictionary(u => u.Project, u => DefDatabase<ResearchProjectDef>.GetNamed(u.Project).IsFinished);
            foreach (var unlock in Unlocks.Where(u => u.Tags != null))
                s.AreEqual(unlock.Tags.Contains("ClassicStart"), startFinished[unlock.Project], unlock.Project + " finished at the start of this classic start (finished only where the original tags it ClassicStart)");
            Find.ResearchManager.ResetAllProgress();
            foreach (var unlock in Unlocks) {
                var project = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(unlock.Project);
                s.Check(project != null, "the research project " + unlock.Project + " should exist");
                if (project == null) continue;
                if (unlock.Tags != null) {
                    s.AreEqual("Heron_ResearchTab", project.tab?.defName, "the research tab of " + unlock.Project);
                    s.AreEqual(string.Join(",", unlock.Tags.OrderBy(t => t)), string.Join(",", (project.tags ?? new List<ResearchProjectTagDef>()).Select(t => t.defName).OrderBy(t => t)), "the start tags of " + unlock.Project);
                    s.AreEqual(unlock.Bench, project.requiredResearchBuilding?.defName, "the research bench required by " + unlock.Project);
                    s.AreEqual(unlock.Level, project.techLevel, "the tech level of " + unlock.Project);
                }
                s.Check(!project.IsFinished, unlock.Project + " should not be finished after the research was reset");
                foreach (var door in unlock.Doors) {
                    var def = ScenarioContext.Def(door);
                    var entries = MenuEntries(def).ToList();
                    s.AreEqual(1, entries.Count, "the build menu category " + def.designationCategory.defName + " should hold one entry for " + door);
                    s.Check(!def.IsResearchFinished, door + " should not count as researched before " + unlock.Project + " is finished");
                    s.Check(entries.Count == 1 && !entries[0].Visible, door + " should not show in the build menu before " + unlock.Project + " is finished");
                }
                Find.ResearchManager.FinishProject(project, false, null, false);
                s.Check(project.IsFinished, unlock.Project + " should be finished after the research manager finished it");
                foreach (var door in unlock.Doors) {
                    var def = ScenarioContext.Def(door);
                    var entries = MenuEntries(def).ToList();
                    s.Check(def.IsResearchFinished, door + " should count as researched after " + unlock.Project + " is finished");
                    s.Check(entries.Count == 1 && entries[0].Visible, door + " should show in the build menu after " + unlock.Project + " is finished");
                }
            }
            foreach (var door in new[] { "PH_DoorDouble", "PH_DoorTriple" }) {
                var entries = MenuEntries(ScenarioContext.Def(door)).ToList();
                s.Check(entries.Count == 1 && entries[0].Visible, door + " has no research project and should show in the build menu from the start");
            }
            s.RequireNoLogErrors();
        }

        static readonly (string stuff, float flammability)[] Stuffs = { ("Steel", 0.4f), ("Plasteel", 0f), ("BlocksGranite", 0f), ("WoodLog", 1f), ("Cloth", 1.2f) };

        static float StuffFlammability(string stuff) => Stuffs.First(x => x.stuff == stuff).flammability;

        [Scenario("doors-fire-flammability-follows-the-stuff-and-curtains-burn-most", MapSize = 40)]
        static void Fire(ScenarioContext s) {
            var cases = new[] {
                ("HeronCurtainTribal", "Cloth"), ("HeronCurtainTribalDouble", "Cloth"), ("HeronCurtainTribalTriple", "Cloth"),
                ("PH_DoorJail", "Steel"), ("PH_DoorJail", "Plasteel"), ("PH_DoorJail", "BlocksGranite"), ("PH_DoorJail", "WoodLog"),
                ("PH_DoorDouble", "Steel"), ("PH_DoorTriple", "Steel"), ("PH_DoorDouble", "WoodLog"),
                ("PH_GateDoubleThick", "WoodLog"), ("PH_GateDoubleThick", "BlocksGranite"), ("PH_AutodoorDouble", "Steel"),
            };
            var cell = s.Cell(0, 0);
            foreach (var (def, stuff) in cases) {
                // the door's own flammability 1.0 times the stuff's factor, from the game's Core stuff defs: steel 0.4, wood 1.0, cloth 1.2, plasteel and granite 0
                var expected = StuffFlammability(stuff);
                var door = s.SpawnBuilding(def, cell, stuff, Rot4.North);
                var what = def + " made of " + stuff;
                var flammability = door.GetStatValue(StatDefOf.Flammability);
                s.Check(Mathf.Abs(expected - flammability) < 0.001f, "the flammability of " + what + ": expected " + expected + " but was " + flammability);
                s.AreEqual(expected > 0f, door.FlammableNow, "whether " + what + " is flammable now");
                var fire = FireUtility.TryStartFireIn(door.Position, s.Map, 0.5f, null);
                s.AreEqual(expected > 0f, fire, "whether a fire starts in the cell of " + what);
                foreach (var f in s.Map.listerThings.ThingsOfDef(ThingDefOf.Fire).ToList()) f.Destroy();
                door.Destroy();
                if (stuff == "Cloth") continue;
                var plain = s.SpawnBuilding("Door", cell, stuff, Rot4.North);
                s.AreEqual(plain.GetStatValue(StatDefOf.Flammability), flammability, "the flammability of " + what + " compared with the game's own door of the same stuff");
                plain.Destroy();
            }
            var curtain = s.SpawnBuilding("HeronCurtainTribal", cell, "Cloth", Rot4.North);
            var jail = s.SpawnBuilding("PH_DoorJail", s.Cell(5, 0), "Steel", Rot4.North);
            s.Check(curtain.GetStatValue(StatDefOf.Flammability) > jail.GetStatValue(StatDefOf.Flammability), "a cloth curtain should be more flammable than a steel jail door");
            s.RequireNoLogErrors();
        }

        [Scenario("doors-curtains-open-faster-and-the-jail-door-is-stronger-than-the-games-door", MapSize = 40)]
        static void SpeedAndStrength(ScenarioContext s) {
            var reference = new[] { "Steel", "WoodLog" }.Select(stuff => (Building_Door)s.SpawnBuilding("Door", s.Cell(-5 - (stuff == "Steel" ? 0 : 2), 0), stuff, Rot4.North)).ToList();
            foreach (var curtain in new[] { "HeronCurtainTribal", "HeronCurtainTribalDouble", "HeronCurtainTribalTriple" }) {
                var door = (Building_Door)s.SpawnBuilding(curtain, s.Cell(0, 0), "Cloth", Rot4.North);
                foreach (var game in reference) {
                    var against = "the game's own door of " + game.Stuff.defName;
                    s.Check(door.GetStatValue(StatDefOf.DoorOpenSpeed) > game.GetStatValue(StatDefOf.DoorOpenSpeed), curtain + " should have a higher open speed than " + against + ": " + door.GetStatValue(StatDefOf.DoorOpenSpeed) + " against " + game.GetStatValue(StatDefOf.DoorOpenSpeed));
                    s.Check(door.TicksToOpenNow < game.TicksToOpenNow, curtain + " should take fewer ticks to open than " + against + ": " + door.TicksToOpenNow + " against " + game.TicksToOpenNow);
                }
                Console.WriteLine("DOORRUN speed " + curtain + ": ticksToOpen=" + door.TicksToOpenNow + " openSpeed=" + door.GetStatValue(StatDefOf.DoorOpenSpeed));
                door.Destroy();
            }
            var steelDoor = reference[0];
            var jail = s.SpawnBuilding("PH_DoorJail", s.Cell(0, 0), "Steel", Rot4.North);
            s.Check(jail.MaxHitPoints > steelDoor.MaxHitPoints, "the jail door should have more hit points than the game's own steel door: " + jail.MaxHitPoints + " against " + steelDoor.MaxHitPoints);
            Console.WriteLine("DOORRUN strength jail=" + jail.MaxHitPoints + " game door=" + steelDoor.MaxHitPoints);
            s.RequireNoLogErrors();
        }
    }
}
