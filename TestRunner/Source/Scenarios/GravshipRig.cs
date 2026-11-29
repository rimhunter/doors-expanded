using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    sealed class ShipDoor
    {
        public string Def;
        public string Stuff;
        public int Dx;
        public int Dz;
        public Rot4 Facing;
        public DoorRing Ring;
        public List<IntVec3> CellsBefore;
        public Rot4 RotationBefore;
        public List<IntVec3> WallsBefore;
        public IntVec3 CenterBefore;

        public string What => Def + " in the ring at slot (" + Dx + "," + Dz + ") with its door facing " + Facing.ToStringHuman();
    }

    sealed class GravshipRig : IDisposable
    {
        public const string Odyssey = "ludeon.rimworld.odyssey";
        // Odyssey's grav engine lifts the substructure within 18.9 cells of it (CompProperties_SubstructureFootprint, Buildings_Gravship.xml);
        // the corners of a deck of 27 by 27 cells around it lie 18.4 cells away. The deck's 729 cells need the engine's SubstructureSupport
        // of 500 and one grav field extender's 250.
        public const int DeckHalf = 13;
        // Ring centers are 9 cells apart, the width of the two-thick ring around the 3x2 blast door, so no two rings overlap.
        public const int SlotStep = 9;

        // The eight slots around the engine; each ring has its door in the wall that faces away from the engine.
        public static readonly (int Dx, int Dz, Rot4 Facing)[] Slots = {
            (0, 1, Rot4.North), (-1, 1, Rot4.North), (1, 1, Rot4.North),
            (1, 0, Rot4.East), (-1, 0, Rot4.West),
            (0, -1, Rot4.South), (-1, -1, Rot4.South), (1, -1, Rot4.South),
        };

        // The game lands a gravship in WorldComponent_GravshipController.PlaceGravship, called from its landing cutscene, which needs a
        // drawn frame; the scenario calls the same method.
        static readonly MethodInfo PlaceGravship = typeof(WorldComponent_GravshipController).GetMethod("PlaceGravship", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ScenarioFailure("the game's WorldComponent_GravshipController has no PlaceGravship method");

        public ScenarioContext S { get; private set; }
        public IntVec3 EngineCell { get; private set; }
        public Building Engine { get; private set; }
        public Building Console { get; private set; }
        public Building Extender { get; private set; }
        public List<ShipDoor> Doors { get; } = new List<ShipDoor>();
        public List<(Blueprint Blueprint, List<IntVec3> CellsBefore, Rot4 RotationBefore)> Blueprints { get; } = new List<(Blueprint, List<IntVec3>, Rot4)>();

        public static void RequireOdyssey() {
            if (!ModsConfig.OdysseyActive)
                throw new ScenarioFailure("this scenario needs Odyssey: run it with --mod " + Odyssey + " (run-all gives it that launch)");
        }

        public static IntVec3 Turn(IntVec3 v, Rot4 turn) {
            switch (turn.AsInt) {
                case 0: return v;
                case 1: return new IntVec3(v.z, 0, -v.x);
                case 2: return new IntVec3(-v.x, 0, -v.z);
                default: return new IntVec3(-v.z, 0, v.x);
            }
        }

        public static Rot4 Turn(Rot4 r, Rot4 turn) => new Rot4((r.AsInt + turn.AsInt) % 4);

        IntVec3 TurnCell(IntVec3 c, Rot4 turn) => EngineCell + Turn(c - EngineCell, turn);

        public static GravshipRig Build(ScenarioContext s, IReadOnlyList<(string Def, string Stuff)> doors) {
            RequireOdyssey();
            if (doors.Count > Slots.Length) throw new ScenarioFailure("a ship holds at most " + Slots.Length + " rings");
            var rig = new GravshipRig { S = s, EngineCell = s.Center };
            try {
                rig.Lay(doors);
            }
            catch {
                rig.Dispose();
                throw;
            }
            return rig;
        }

        CellRect Deck => CellRect.CenteredOn(EngineCell, DeckHalf);

        void Lay(IReadOnlyList<(string Def, string Stuff)> doors) {
            var substructure = DefDatabase<TerrainDef>.GetNamed("Substructure");
            foreach (var c in Deck.Cells) S.Map.terrainGrid.SetFoundation(c, substructure);
            Engine = S.SpawnBuilding("GravEngine", EngineCell);
            Console = S.SpawnBuilding("PilotConsole", EngineCell + new IntVec3(0, 0, 3));
            Extender = S.SpawnBuilding("GravFieldExtender", EngineCell + new IntVec3(-3, 0, -3));
            for (var i = 0; i < doors.Count; i++) {
                var slot = Slots[i];
                var door = new ShipDoor { Def = doors[i].Def, Stuff = doors[i].Stuff, Dx = slot.Dx, Dz = slot.Dz, Facing = slot.Facing };
                var center = EngineCell + new IntVec3(slot.Dx * SlotStep, 0, slot.Dz * SlotStep);
                if (door.Def == "Door") door.Ring = DoorRing.BuildVanilla(S, slot.Facing, "Door", center);
                else door.Ring = DoorRing.Build(S, door.Def, slot.Facing, DoorFacts.PlacedRotation(door.Def, slot.Facing), door.Stuff, center);
                Doors.Add(door);
            }
            var engine = (Building_GravEngine)Engine;
            engine.ForceSubstructureDirty();
            var valid = engine.ValidSubstructure;
            var off = Doors.SelectMany(d => d.Ring.DoorCells.Concat(d.Ring.WallCells)).Where(c => !valid.Contains(c)).ToList();
            if (off.Count > 0) throw new ScenarioFailure("ring cells outside the engine's valid substructure: " + string.Join(" ", off.Take(10)));
        }

        public Blueprint AddBlueprint(string def, IntVec3 offset, string stuff) {
            var blueprint = S.PlaceBlueprint(def, EngineCell + offset, stuff, Rot4.North);
            Blueprints.Add((blueprint, null, Rot4.North));
            return blueprint;
        }

        List<IntVec3> CellsOf(Thing thing) =>
            Deck.ExpandedBy(4).Cells.Where(c => c.InBounds(S.Map) && c.GetThingList(S.Map).Contains(thing)).ToList();


        // Lifts the ship with the game's own GravshipUtility.GenerateGravship, turns it as the landing marker turns it (Gravship.Rotation)
        // and lands it on the same engine cell with the game's own landing method.
        public void LaunchAndLand(Rot4 turn) {
            foreach (var d in Doors) {
                d.CellsBefore = d.Ring.DoorCells.ToList();
                d.RotationBefore = d.Ring.ActualRotation;
                d.WallsBefore = d.Ring.Walls.Select(w => w.Position).ToList();
                d.CenterBefore = d.Ring.Center;
            }
            for (var i = 0; i < Blueprints.Count; i++)
                Blueprints[i] = (Blueprints[i].Blueprint, CellsOf(Blueprints[i].Blueprint), Blueprints[i].Blueprint.Rotation);
            var ship = GravshipUtility.GenerateGravship((Building_GravEngine)Engine) ?? throw new ScenarioFailure("GravshipUtility.GenerateGravship returned no gravship");
            var left = Doors.Where(d => d.Ring.Door.Spawned).Select(d => d.What).ToList();
            if (left.Count > 0) throw new ScenarioFailure("the launch should lift every door, but these stayed on the map: " + string.Join(", ", left));
            if (!ship.Things.Contains(Engine) || Doors.Any(d => !ship.Things.Contains(d.Ring.Door)) || Blueprints.Any(b => !ship.Things.Contains(b.Blueprint)))
                throw new ScenarioFailure("the gravship should carry the engine, every door and every blueprint");
            ship.Rotation = turn;
            PlaceGravship.Invoke(Find.GravshipController, new object[] { ship, EngineCell, S.Map });
            Current.Game.Gravship = null;
            S.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
            S.Map.reachability.ClearCache();
            S.Tick(DoorRing.SettleTicks);
            foreach (var d in Doors) d.Ring.Moved(TurnCell(d.CenterBefore, turn), Turn(d.Facing, turn));
        }


        // The rotation the game gives a door turned with the ship, and this mod's rule that a door that cannot face south faces north instead.
        // A one-cell door takes its rotation from its walls when it is drawn (Building_Door.DoorPreDraw), which a headless game never does,
        // and its rotation does not change its cell, so it is not checked.
        public static Rot4 ExpectedRotation(ShipDoor d, Rot4 turn) {
            return DoorFacts.PlacedRotation(d.Def, Turn(d.RotationBefore, turn));
        }

        // Checks from the game's thing grid that each door holds exactly the cells its old cells turn to, that every wall turned with it and
        // that the ring has no hole. Returns the failures; the caller reports them.
        public List<string> CheckLanded(Rot4 turn) {
            var failures = new List<string>();
            var map = S.Map;
            foreach (var d in Doors) {
                var what = d.What + " after the ship landed turned " + turn.ToStringHuman();
                var door = d.Ring.Door;
                if (!door.Spawned) {
                    failures.Add(what + ": the door is gone from the map (destroyed " + door.Destroyed + ")");
                    continue;
                }
                var origin = TurnCell(d.CenterBefore, turn);
                var expected = d.CellsBefore.Select(c => TurnCell(c, turn)).ToList();
                var actual = Deck.ExpandedBy(4).Cells.Where(c => c.InBounds(map) && c.GetThingList(map).Contains(door)).ToList();
                if (DoorRing.Offsets(expected, origin) != DoorRing.Offsets(actual, origin))
                    failures.Add(what + ": the door's cells (offsets from the ring center) expected <" + DoorRing.Offsets(expected, origin) + "> but were <" + DoorRing.Offsets(actual, origin) + ">");
                var rotation = ExpectedRotation(d, turn);
                if (d.CellsBefore.Count > 1 && door.Rotation != rotation)
                    failures.Add(what + ": the door's rotation expected <" + rotation.ToStringHuman() + "> but was <" + door.Rotation.ToStringHuman() + ">");
                var walls = d.Ring.Walls.Where(w => w.Spawned).Select(w => w.Position).ToList();
                var wallsExpected = d.WallsBefore.Select(c => TurnCell(c, turn)).ToList();
                if (DoorRing.Offsets(walls, origin) != DoorRing.Offsets(wallsExpected, origin))
                    failures.Add(what + ": the ring's walls expected <" + DoorRing.Offsets(wallsExpected, origin) + "> but were <" + DoorRing.Offsets(walls, origin) + ">");
                var holes = d.Ring.Holes();
                if (holes.Count > 0)
                    failures.Add(what + ": cells of the ring with no wall and no door (offsets from the ring center): " + DoorRing.Offsets(holes, origin));
                var stray = actual.Where(c => !expected.Contains(c)).ToList();
                if (stray.Count > 0)
                    failures.Add(what + ": the door also holds cells outside its turned cells: " + DoorRing.Offsets(stray, origin));
            }
            foreach (var (blueprint, before, rotationBefore) in Blueprints) {
                var what = "the blueprint of " + blueprint.def.entityDefToBuild.defName + " after the ship landed turned " + turn.ToStringHuman();
                if (!blueprint.Spawned) {
                    failures.Add(what + ": the blueprint is gone from the map (destroyed " + blueprint.Destroyed + ")");
                    continue;
                }
                var expected = before.Select(c => TurnCell(c, turn)).ToList();
                var actual = CellsOf(blueprint);
                if (DoorRing.Offsets(expected, EngineCell) != DoorRing.Offsets(actual, EngineCell))
                    failures.Add(what + ": its cells (offsets from the engine) expected <" + DoorRing.Offsets(expected, EngineCell) + "> but were <" + DoorRing.Offsets(actual, EngineCell) + ">");
                var rotation = DoorFacts.PlacedRotation(blueprint.def.entityDefToBuild.defName, Turn(rotationBefore, turn));
                if (blueprint.Rotation != rotation)
                    failures.Add(what + ": its rotation expected <" + rotation.ToStringHuman() + "> but was <" + blueprint.Rotation.ToStringHuman() + ">");
            }
            return failures;
        }

        public void Dispose() {
            foreach (var d in Doors) d.Ring?.Dispose();
            foreach (var b in Blueprints)
                if (!b.Blueprint.Destroyed) b.Blueprint.Destroy();
            if (Console != null && !Console.Destroyed) Console.Destroy();
            if (Extender != null && !Extender.Destroyed) Extender.Destroy();
            if (Engine != null && !Engine.Destroyed) Engine.Destroy();
            if (Current.Game.Gravship != null) Current.Game.Gravship = null;
            foreach (var c in Deck.Cells)
                if (S.Map.terrainGrid.FoundationAt(c) != null) S.Map.terrainGrid.RemoveFoundation(c, false);
            S.Map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
            S.Map.reachability.ClearCache();
        }
    }
}
