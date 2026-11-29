using System;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    // A map in orbit (Odyssey's space biome, the only biome in vacuum), generated the way a gravship's arrival generates one
    // (GravshipUtility.ArriveNewMap: the orbit layer's default map world object on a free tile), and removed afterwards.
    sealed class OrbitMap : IDisposable
    {
        public const int Size = 50;

        public Map Map { get; private set; }
        public ScenarioContext S { get; private set; }
        ScenarioContext outer;
        MapParent parent;

        public static OrbitMap Generate(ScenarioContext s) {
            GravshipRig.RequireOdyssey();
            var orbit = Find.WorldGrid.Orbit ?? throw new ScenarioFailure("the world has no orbit layer");
            var tile = TileFinder.RandomSettlementTileFor(orbit, Faction.OfPlayer);
            if (!tile.Valid) throw new ScenarioFailure("no free tile in orbit");
            var orbitMap = new OrbitMap { outer = s };
            orbitMap.parent = (MapParent)WorldObjectMaker.MakeWorldObject(tile.LayerDef.DefaultWorldObject);
            orbitMap.parent.Tile = tile;
            Find.WorldObjects.Add(orbitMap.parent);
            if (orbitMap.parent.def.canHaveFaction) orbitMap.parent.SetFaction(Faction.OfPlayer);
            try {
                orbitMap.Map = GetOrGenerateMapUtility.GetOrGenerateMap(tile, new IntVec3(Size, 1, Size), orbitMap.parent.def);
                if (!orbitMap.Map.Biome.inVacuum) throw new ScenarioFailure("the map generated in orbit (biome " + orbitMap.Map.Biome.defName + ") is not in vacuum");
                orbitMap.S = new ScenarioContext(orbitMap.Map, 170, s.PlayerLogPath);
                // The game removes a map in orbit that holds no colonist and no grav engine (SpaceMapParent.ShouldRemoveMapNow); a
                // ship's engine keeps it, as it does for a player's gravship in orbit.
                orbitMap.S.SpawnBuilding("GravEngine", orbitMap.S.Cell(-Size / 2 + 4, -Size / 2 + 4));
            }
            catch {
                orbitMap.Dispose();
                throw;
            }
            return orbitMap;
        }

        public void Dispose() {
            if (Map != null) Current.Game.DeinitAndRemoveMap(Map, false);
            if (parent != null && Find.WorldObjects.Contains(parent)) Find.WorldObjects.Remove(parent);
            DoorRing.ShowMap(outer);
        }
    }

    static class OrbitVacuum
    {
        // The game's room vacuum exchange runs every 250 ticks (VacuumComponent.MapComponentTick); four exchanges.
        const int ExchangeTicks = 1000;
        // A leaking room of 25 cells beside the open space outside takes the space's vacuum in one exchange; a sealed one keeps 0.
        const float Sealed = 0.01f;
        const float Leaked = 0.5f;

        // Whether a closed door of this def and stuff keeps the air of its room: the game's own door and its autodoor are airtight
        // when made of a metal (Core Buildings_Structure.xml, isStuffableAirtight; the stuffs with isAirtight are the metals), its
        // ornate door never. The mod's doors are expected to follow the game's door: a metal door holds, a wooden, stone, cloth or
        // leather one does not.
        static readonly (string Def, string Stuff, bool Holds)[] Cases = {
            ("Door", "Steel", true), ("Door", "WoodLog", false), ("OrnateDoor", "Steel", false),
            ("PH_DoorDouble", "Steel", true), ("PH_DoorDouble", "WoodLog", false), ("PH_DoorDouble", "BlocksGranite", false),
            ("PH_DoorTriple", "Steel", true), ("PH_AutodoorDouble", "Steel", true), ("PH_AutodoorTriple", "Steel", true),
            ("PH_DoorJail", "Steel", true), ("PH_DoorJail", "WoodLog", false), ("PH_GateDoubleThick", "Steel", true), ("PH_GateDoubleThick", "WoodLog", false),
            ("HeronCurtainTribal", "Cloth", false), ("HeronCurtainTribalDouble", "Cloth", false), ("HeronCurtainTribalTriple", "Leather_Plain", false),
            ("PH_DoorRemoteSingle", "Steel", true), ("PH_DoorRemoteDouble", "Steel", true), ("PH_DoorRemoteTriple", "Plasteel", true),
            ("PH_DoorBlastSingle", "Steel", true), ("PH_DoorBlastDoor", "Steel", true), ("PH_DoorThickBlastDoor", "Steel", true),
        };

        static void Prepare(OrbitMap orbit, CellRect work) {
            var map = orbit.Map;
            foreach (var t in map.listerThings.AllThings.Where(t => t.Spawned && work.Overlaps(t.OccupiedRect())).ToList()) t.Destroy();
            var substructure = DefDatabase<TerrainDef>.GetNamed("Substructure");
            foreach (var c in work.Cells) {
                map.roofGrid.SetRoof(c, null);
                if (map.terrainGrid.FoundationAt(c) == null) map.terrainGrid.SetFoundation(c, substructure);
            }
        }

        [Scenario("orbit-a-closed-metal-door-keeps-the-air-of-its-room-and-a-wood-stone-or-cloth-door-lets-it-out", MapSize = 30, MaxSeconds = 170, Mods = GravshipRig.Odyssey)]
        static void Airtight(ScenarioContext s) {
            using (var orbit = OrbitMap.Generate(s)) {
                var o = orbit.S;
                Prepare(orbit, CellRect.CenteredOn(o.Center, DoorRing.InteriorHalf + 6));
                foreach (var (def, stuff, holds) in Cases) {
                    var what = def + " made of " + stuff + " in the wall of a roofed room in orbit";
                    using (var ring = def == "Door" ? DoorRing.BuildVanilla(o, Rot4.North, "Door") : DoorRing.Build(o, def, Rot4.North, Rot4.North, stuff)) {
                        if (def == "Door") {
                            ring.Door.Destroy();
                            ring.Track(o.SpawnBuilding("Door", ring.Placement, stuff));
                        }
                        foreach (var c in ring.Interior.Cells) orbit.Map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
                        ring.Close();
                        orbit.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
                        var door = ring.Placement.GetEdifice(orbit.Map) as Building_Door ?? throw new ScenarioFailure("no door at the placement cell of " + what);
                        var room = ring.Center.GetRoom(orbit.Map);
                        if (room.ExposedToSpace) throw new ScenarioFailure("the room behind " + what + " should be sealed from space but is exposed");
                        if (room.CellCount != 25) throw new ScenarioFailure("the room behind " + what + " should be its 25 interior cells, has " + room.CellCount);
                        // As the game does for a sealed room of a gravship that lands (GravshipPlacementUtility.ApplyTemperatureVacuumFromBase).
                        room.Vacuum = 0f;
                        o.Tick(ExchangeTicks);
                        var vacuum = ring.Center.GetRoom(orbit.Map).Vacuum;
                        Console.WriteLine("DOORRUN orbit " + what + ": door open " + door.Open + ", airtight " + door.IsAirtight + ", room vacuum " + vacuum.ToString("F2"));
                        s.Check(!door.Open, what + " should stay closed while the air is measured");
                        if (holds) s.Check(vacuum <= Sealed, "the closed " + what + " should keep the air in: the room's vacuum went from 0 to " + vacuum.ToString("F2") + " in " + ExchangeTicks + " ticks");
                        else s.Check(vacuum >= Leaked, "the closed " + what + " should let the air out as the game's own door of that stuff does: the room's vacuum went from 0 to " + vacuum.ToString("F2") + " in " + ExchangeTicks + " ticks");
                    }
                }
            }
            s.RequireNoLogErrors();
        }
    }
}
