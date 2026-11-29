using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace RimhunterTestRunner.Scenarios
{
    enum Walker
    {
        Colonist,
        Prisoner,
        TameDog,
        TameRoamer,
        WildAnimal,
        Raider,
    }

    sealed class WalkResult
    {
        public Walker Kind;
        public IntVec3 Start;
        public IntVec3 Destination;
        public bool ReachableWithoutBashing;
        public bool ReachableBashing;
        public bool Arrived;
        public int ArrivedAtTick;
        public IntVec3 End;
        public bool DoorOpenWhileAtDoor;

        public bool StandsAtDestination => End == Destination;

        public override string ToString() =>
            Kind + " from " + Start + " to " + Destination + " reach=" + ReachableWithoutBashing + " reachBashing=" + ReachableBashing +
            " arrived=" + Arrived + (Arrived ? "@" + ArrivedAtTick : "") + " end=" + End + " doorOpenWhileAtDoor=" + DoorOpenWhileAtDoor;
    }

    sealed class RoomReading
    {
        public int AllRooms;
        public string InteriorCells;
        public bool InteriorIsProperRoom;
        public bool InteriorIsOutdoors;
        public int InteriorRegions;
        public List<string> DoorRooms = new List<string>();
        public bool DoorCellsShareARoom;
        public bool DoorRoomIsDoorway;
        public bool InteriorIsOutsideRoom;
        public int DistinctRoomsAroundTheRing;

        public override string ToString() =>
            "allRooms=" + AllRooms + " interiorCells=" + InteriorCells + " proper=" + InteriorIsProperRoom + " outdoors=" + InteriorIsOutdoors +
            " interiorRegions=" + InteriorRegions + " doorRooms=[" + string.Join(" | ", DoorRooms) + "] doorShareRoom=" + DoorCellsShareARoom +
            " doorway=" + DoorRoomIsDoorway + " distinctAroundRing=" + DistinctRoomsAroundTheRing;
    }

    sealed class DoorRing : IDisposable
    {
        public const int InteriorHalf = 2;

        // The longest door cycle: the slowest unpowered opening (about 100 ticks) plus the 110 ticks a door stays open, with margin.
        public const int CycleTicks = 400;
        // Two ticks let the door's first Tick and the region and room updater run once after the ring is built.
        public const int SettleTicks = 2;
        // The longest walk, around the whole ring (about 30 cells) and in through a door at the slowest pawn speed, with margin.
        public const int WalkMaxTicks = 900;
        // A blocked pawn needs this long to fail its path and show that it stays out; about 7 cells of walking.
        public const int WalkMinTicks = 90;
        const int StayPutTicks = 6000;

        public ScenarioContext S { get; private set; }
        public string DefName { get; private set; }
        public Rot4 Facing { get; private set; }
        public IntVec3 Center { get; private set; }
        public CellRect Interior { get; private set; }
        public int Thickness { get; private set; }
        public IntVec3 Placement { get; private set; }
        public Building_Door Door { get; private set; }
        public IReadOnlyList<IntVec3> DoorCells { get; private set; }

        readonly List<Thing> built = new List<Thing>();
        readonly List<Thing> walls = new List<Thing>();
        readonly List<Pawn> pawns = new List<Pawn>();

        public IReadOnlyList<Thing> Walls => walls;

        public T Track<T>(T thing) where T : Thing {
            built.Add(thing);
            return thing;
        }

        public Pawn TrackPawn(Pawn pawn) {
            pawns.Add(pawn);
            return pawn;
        }

        public Rot4 ActualRotation => Door.Rotation;

        // The game's designators and float menus act on the map the player is looking at (Find.CurrentMap). In a launch with an expansion
        // the current map was seen to be another map at the start of a scenario, so a scenario that uses them shows its own map first.
        public static void ShowMap(ScenarioContext s) {
            if (Find.CurrentMap != s.Map) Current.Game.CurrentMap = s.Map;
        }

        // The runner sets the top terrain of a scenario's map to soil but leaves a foundation (a road's, for one) and temporary terrain,
        // which the game's placement check reads first (TerrainGrid.TerrainAt). In a launch with Odyssey a placement on such a cell was
        // refused for its terrain, so a scenario that checks placement lays plain soil there first and says what it removed.
        public static void PlainSoil(ScenarioContext s, CellRect area) {
            var grid = s.Map.terrainGrid;
            foreach (var c in area.Cells) {
                if (grid.TerrainAt(c) == TerrainDefOf.Soil) continue;
                Console.WriteLine("DOORRUN plain soil at " + c + ": was " + grid.TerrainAt(c).defName + " (foundation " + grid.FoundationAt(c)?.defName + ", temporary " + grid.TempTerrainAt(c)?.defName + ", top " + grid.TopTerrainAt(c)?.defName + ")");
                if (grid.TempTerrainAt(c) != null) grid.RemoveTempTerrain(c);
                if (grid.FoundationAt(c) != null) grid.RemoveFoundation(c, false);
                grid.SetTerrain(c, TerrainDefOf.Soil);
                if (grid.TerrainAt(c) != TerrainDefOf.Soil) throw new ScenarioFailure("the terrain at " + c + " is still " + grid.TerrainAt(c).defName + " after laying soil");
            }
        }

        public static IntVec3 Lateral(Rot4 side) => side.IsHorizontal ? IntVec3.North : IntVec3.East;

        public static DoorRing Build(ScenarioContext s, string defName, Rot4 facing, Rot4 rotation, string stuffDefName = null, IntVec3? center = null) {
            var ring = new DoorRing { S = s, DefName = defName, Facing = facing, Center = center ?? s.Center };
            var def = ScenarioContext.Def(defName);
            ring.Interior = CellRect.CenteredOn(ring.Center, InteriorHalf);
            var wanted = GenAdj.OccupiedRect(IntVec3.Zero, rotation, def.size);
            ring.Thickness = facing.IsHorizontal ? wanted.Width : wanted.Height;
            var width = facing.IsHorizontal ? wanted.Height : wanted.Width;
            var min = ring.OpeningMin(width, ring.Thickness);
            ring.Placement = new IntVec3(min.x - wanted.minX, 0, min.z - wanted.minZ);
            if (def.size == IntVec2.One) {
                ring.BuildWalls(new[] { ring.Placement });
                ring.SpawnDoor(stuffDefName, rotation);
            }
            else {
                ring.SpawnDoor(stuffDefName, rotation);
                ring.BuildWalls(ring.DoorCells);
            }
            ring.Finish();
            return ring;
        }

        public static DoorRing BuildVanilla(ScenarioContext s, Rot4 facing, string defName = "Door", IntVec3? center = null) {
            var ring = new DoorRing { S = s, DefName = defName, Facing = facing, Center = center ?? s.Center, Thickness = 1 };
            ring.Interior = CellRect.CenteredOn(ring.Center, InteriorHalf);
            ring.Placement = ring.OpeningMin(1, 1);
            ring.BuildWalls(new[] { ring.Placement });
            ring.SpawnDoor(null, facing);
            ring.Finish();
            return ring;
        }

        IntVec3 OpeningMin(int width, int depth) {
            var half = (width - 1) / 2;
            switch (Facing.AsInt) {
                case 0: return new IntVec3(Center.x - half, 0, Interior.maxZ + 1);
                case 2: return new IntVec3(Center.x - half, 0, Interior.minZ - depth);
                case 1: return new IntVec3(Interior.maxX + 1, 0, Center.z - half);
                default: return new IntVec3(Interior.minX - depth, 0, Center.z - half);
            }
        }

        void SpawnDoor(string stuffDefName, Rot4 rotation) {
            var building = S.SpawnBuilding(DefName, Placement, stuffDefName, rotation);
            built.Add(building);
            Door = building as Building_Door ?? throw new ScenarioFailure(DefName + " did not spawn as a door: " + building.GetType().FullName);
            ReadDoorCells();
        }

        void ReadDoorCells() {
            var window = CellRect.CenteredOn(Center, InteriorHalf + 6);
            DoorCells = window.Cells.Where(c => c.InBounds(S.Map) && c.GetThingList(S.Map).Contains(Door)).OrderBy(c => c.x).ThenBy(c => c.z).ToList();
        }

        public void Moved(IntVec3 center, Rot4 facing) {
            Center = center;
            Facing = facing;
            Interior = CellRect.CenteredOn(center, InteriorHalf);
            Placement = Door.Position;
            ReadDoorCells();
        }

        public IEnumerable<IntVec3> WallCells => Interior.ExpandedBy(Thickness).Cells.Where(c => !Interior.Contains(c));

        public static List<IntVec3> Holes(Map map, CellRect interior, int thickness, Thing door, Func<Thing, bool> isWall) =>
            interior.ExpandedBy(thickness).Cells.Where(c => !interior.Contains(c)).Where(c => { var e = c.GetEdifice(map); return e == null || (e != door && !isWall(e)); }).ToList();

        public List<IntVec3> Holes() => Holes(S.Map, Interior, Thickness, Door, walls.Contains);

        public static string Offsets(IEnumerable<IntVec3> cells, IntVec3 origin) =>
            string.Join(" ", cells.OrderBy(c => c.x).ThenBy(c => c.z).Select(c => (c.x - origin.x) + "," + (c.z - origin.z)));

        void BuildWalls(IEnumerable<IntVec3> doorCells) {
            var outer = Interior.ExpandedBy(Thickness);
            var open = new HashSet<IntVec3>(doorCells);
            foreach (var c in outer.Cells) {
                if (Interior.Contains(c) || open.Contains(c)) continue;
                var wall = S.SpawnBuilding("Wall", c, "Steel");
                built.Add(wall);
                walls.Add(wall);
            }
        }

        void Finish() {
            S.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
            S.Map.reachability.ClearCache();
            S.Tick(SettleTicks);
            S.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
        }

        public string DoorOffsets() =>
            string.Join(" ", DoorCells.Select(c => (c.x - Placement.x) + "," + (c.z - Placement.z)));

        public IntVec3 Start(Rot4 side, int lateral) =>
            Center + side.FacingCell * (InteriorHalf + Thickness + 2) + Lateral(side) * lateral;

        public IntVec3 Destination(int index) => Center + IntVec3.East * (index - 2);

        public void Close() {
            S.Tick(CycleTicks);
        }

        public Pawn SpawnWalker(Walker kind, IntVec3 cell) {
            Pawn pawn;
            switch (kind) {
                case Walker.Colonist:
                    pawn = Generate(PawnKindDefOf.Colonist, Faction.OfPlayer);
                    break;
                case Walker.Prisoner:
                    pawn = Generate(PawnKindDef.Named("Drifter"), null);
                    break;
                case Walker.TameDog:
                    pawn = Generate(PawnKindDef.Named("Husky"), Faction.OfPlayer);
                    break;
                case Walker.TameRoamer:
                    pawn = Generate(PawnKindDef.Named("Muffalo"), Faction.OfPlayer);
                    break;
                case Walker.WildAnimal:
                    pawn = Generate(PawnKindDef.Named("Muffalo"), null);
                    break;
                default:
                    var raiders = HostileFaction();
                    pawn = Generate(RaiderKind(raiders), raiders);
                    break;
            }
            GenSpawn.Spawn(pawn, cell, S.Map);
            if (kind == Walker.Prisoner) pawn.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            pawns.Add(pawn);
            return pawn;
        }

        // The raider comes from a hostile humanlike faction the world has: which ones a world holds depends on the loaded expansions
        // (with Biotech the test world has no pirates). The faction with the lowest load id is taken, so a world always gives the same one.
        public static Faction HostileFaction() {
            var all = Find.FactionManager.AllFactionsListForReading;
            return all.Where(f => !f.IsPlayer && !f.Hidden && !f.temporary && !f.defeated && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && CombatKinds(f).Any())
                .OrderBy(f => f.loadID).FirstOrDefault()
                ?? throw new ScenarioFailure("the world has no hostile humanlike faction to send a raider from; its factions: " +
                    string.Join(", ", all.Select(f => f.def.defName + " hostile=" + f.HostileTo(Faction.OfPlayer) + " hidden=" + f.Hidden + " temporary=" + f.temporary +
                        " defeated=" + f.defeated + " humanlike=" + f.def.humanlikeFaction + " combat kinds=" + CombatKinds(f).Count())));
        }

        // The pawn kinds the faction sends in a raid (its combat pawn group maker); the first one listed is taken.
        static IEnumerable<PawnKindDef> CombatKinds(Faction f) =>
            (f.def.pawnGroupMakers ?? new List<PawnGroupMaker>()).Where(m => m.kindDef == PawnGroupKindDefOf.Combat).SelectMany(m => m.options).Select(o => o.kind).Where(k => k.RaceProps.Humanlike);

        static PawnKindDef RaiderKind(Faction f) => CombatKinds(f).First();

        static Pawn Generate(PawnKindDef kind, Faction faction) =>
            PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 25f, fixedChronologicalAge: 25f, validatorPostGear: p => p.health.capacities.GetLevel(PawnCapacityDefOf.Moving) >= 1f));

        public List<WalkResult> SendIn(Rot4 side, IReadOnlyList<Walker> kinds) =>
            SendThrough(kinds, i => Start(side, i - kinds.Count / 2), Destination);

        public List<WalkResult> SendOut(IReadOnlyList<Walker> kinds) =>
            SendThrough(kinds, Destination, i => Start(Facing, i - kinds.Count / 2));

        bool AtDoor(IntVec3 cell) => DoorCells.Any(d => Math.Abs(d.x - cell.x) <= 1 && Math.Abs(d.z - cell.z) <= 1);

        List<WalkResult> SendThrough(IReadOnlyList<Walker> kinds, Func<int, IntVec3> startOf, Func<int, IntVec3> destinationOf) {
            var list = new List<(WalkResult result, Pawn pawn)>();
            for (var index = 0; index < kinds.Count; index++) {
                var start = startOf(index);
                var pawn = SpawnWalker(kinds[index], start);
                var result = new WalkResult { Kind = kinds[index], Start = start, Destination = destinationOf(index) };
                S.Map.reachability.ClearCache();
                result.ReachableWithoutBashing = S.Map.reachability.CanReach(start, result.Destination, PathEndMode.OnCell, TraverseParms.For(pawn, Danger.Deadly, TraverseMode.ByPawn, canBashDoors: false));
                result.ReachableBashing = S.Map.reachability.CanReach(start, result.Destination, PathEndMode.OnCell, TraverseParms.For(pawn, Danger.Deadly, TraverseMode.ByPawn, canBashDoors: true));
                list.Add((result, pawn));
            }
            foreach (var (result, pawn) in list) {
                var go = JobMaker.MakeJob(JobDefOf.Goto, result.Destination);
                go.locomotionUrgency = LocomotionUrgency.Sprint;
                pawn.jobs.StartJob(go, JobCondition.InterruptForced);
                var stay = JobMaker.MakeJob(JobDefOf.Wait);
                stay.expiryInterval = StayPutTicks;
                pawn.jobs.jobQueue.EnqueueLast(stay);
            }
            for (var tick = 0; tick < WalkMaxTicks; tick++) {
                S.Tick(1);
                foreach (var (result, pawn) in list) {
                    if (Door.Open && AtDoor(pawn.Position)) result.DoorOpenWhileAtDoor = true;
                    if (!result.Arrived && pawn.Position == result.Destination) {
                        result.Arrived = true;
                        result.ArrivedAtTick = tick;
                    }
                }
                if (tick >= WalkMinTicks && list.All(l => l.result.Arrived || !l.result.ReachableWithoutBashing)) break;
            }
            S.Tick(1);
            foreach (var (result, pawn) in list) result.End = pawn.Position;
            foreach (var (_, pawn) in list) {
                if (!pawn.Destroyed) pawn.Destroy();
                pawns.Remove(pawn);
            }
            return list.Select(l => l.result).ToList();
        }

        public RoomReading ReadRooms() {
            var map = S.Map;
            map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
            var reading = new RoomReading { AllRooms = map.regionGrid.AllRooms.Count };
            var interiorRoom = Center.GetRoom(map);
            reading.InteriorCells = string.Join(" ", interiorRoom.Cells.OrderBy(c => c.x).ThenBy(c => c.z).Select(c => (c.x - Center.x) + "," + (c.z - Center.z)));
            reading.InteriorIsProperRoom = interiorRoom.ProperRoom;
            reading.InteriorIsOutdoors = interiorRoom.PsychologicallyOutdoors;
            reading.InteriorRegions = interiorRoom.RegionCount;
            var doorRooms = DoorCells.Select(c => c.GetRoom(map)).ToList();
            foreach (var room in doorRooms.Distinct())
                reading.DoorRooms.Add(room == null ? "none" : string.Join(" ", room.Cells.OrderBy(c => c.x).ThenBy(c => c.z).Select(c => (c.x - Center.x) + "," + (c.z - Center.z))));
            reading.DoorCellsShareARoom = doorRooms.Distinct().Count() == 1;
            reading.DoorRoomIsDoorway = doorRooms.All(r => r != null && r.IsDoorway);
            var around = new List<Room> { interiorRoom };
            around.AddRange(doorRooms);
            foreach (var side in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
                around.Add(Start(side, 0).GetRoom(map));
            reading.DistinctRoomsAroundTheRing = around.Where(r => r != null).Distinct().Count();
            reading.InteriorIsOutsideRoom = around.Skip(1 + doorRooms.Count).Any(r => r == interiorRoom);
            return reading;
        }

        public void Dispose() {
            // A colonist roofs a closed room in the home area (the game's build-roof area); the roof would collapse on the next ring built here.
            foreach (var c in Interior.ExpandedBy(Thickness).Cells.Where(c => c.InBounds(S.Map))) {
                S.Map.areaManager.BuildRoof[c] = false;
                S.Map.roofGrid.SetRoof(c, null);
            }
            foreach (var pawn in pawns.ToList())
                if (!pawn.Destroyed) pawn.Destroy();
            pawns.Clear();
            foreach (var thing in built.ToList())
                if (!thing.Destroyed) thing.Destroy();
            built.Clear();
            S.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
            S.Map.reachability.ClearCache();
        }
    }
}
