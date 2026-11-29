using System.Collections.Generic;
using System.Linq;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    sealed class DoorFact
    {
        public string Def;
        public int Width;
        public string Stuff;
        public bool CannotFaceSouth;
        public bool RoamersPass;
        public int HitPoints;
    }

    static class DoorFacts
    {
        // Literals recorded from the original's 1.5 defs (tag original-1.5, Defs/ThingDef_Building/Heron_Doors.xml):
        // the size, the rotatesSouth false of the jail door and the gate, and roamerCanOpen true on the three curtains.
        public static readonly DoorFact[] All = {
            new DoorFact { Def = "PH_DoorDouble", Width = 2, Stuff = "Steel" },
            new DoorFact { Def = "PH_DoorTriple", Width = 3, Stuff = "Steel" },
            new DoorFact { Def = "PH_AutodoorDouble", Width = 2, Stuff = "Steel" },
            new DoorFact { Def = "PH_AutodoorTriple", Width = 3, Stuff = "Steel" },
            new DoorFact { Def = "PH_DoorJail", Width = 1, Stuff = "Steel", CannotFaceSouth = true },
            new DoorFact { Def = "HeronCurtainTribal", Width = 1, Stuff = "Cloth", RoamersPass = true },
            new DoorFact { Def = "HeronCurtainTribalDouble", Width = 2, Stuff = "Cloth", RoamersPass = true },
            new DoorFact { Def = "HeronCurtainTribalTriple", Width = 3, Stuff = "Cloth", RoamersPass = true },
            new DoorFact { Def = "PH_GateDoubleThick", Width = 2, Stuff = "WoodLog", CannotFaceSouth = true },
            new DoorFact { Def = "Autodoor", Width = 1, Stuff = "Steel" },
        };

        // Literals from the original's 1.5 defs (tag original-1.5: Defs/ThingDef_Building/Heron_Doors.xml, Heron_RemoteDoorsAndButtons.xml,
        // Patches/VanillaDoors.xml gives the game's Autodoor remoteDoor true): the size, rotatesSouth false of the blast doors,
        // and MaxHitPoints, which steel (stuff factor 1) leaves unchanged.
        public static readonly DoorFact[] Remote = {
            new DoorFact { Def = "PH_DoorRemoteSingle", Width = 1, Stuff = "Steel", HitPoints = 160 },
            new DoorFact { Def = "PH_DoorRemoteDouble", Width = 2, Stuff = "Steel", HitPoints = 320 },
            new DoorFact { Def = "PH_DoorRemoteTriple", Width = 3, Stuff = "Steel", HitPoints = 480 },
            new DoorFact { Def = "PH_DoorBlastSingle", Width = 1, Stuff = "Steel", CannotFaceSouth = true, HitPoints = 500 },
            new DoorFact { Def = "PH_DoorBlastDoor", Width = 2, Stuff = "Steel", CannotFaceSouth = true, HitPoints = 1000 },
            new DoorFact { Def = "PH_DoorThickBlastDoor", Width = 3, Stuff = "Steel", CannotFaceSouth = true, HitPoints = 2000 },
            new DoorFact { Def = "Autodoor", Width = 1, Stuff = "Steel" },
            new DoorFact { Def = "PH_AutodoorDouble", Width = 2, Stuff = "Steel", HitPoints = 320 },
            new DoorFact { Def = "PH_AutodoorTriple", Width = 3, Stuff = "Steel", HitPoints = 480 },
        };

        public static DoorFact RemoteOf(string def) => Remote.First(d => d.Def == def);

        // A player cannot place a door that cannot face south facing south (the placement rotation skips it), so a ring whose door
        // sits in the south wall gets it with rotation north.
        public static Rot4 PlacedRotation(DoorFact door, Rot4 facing) => PlacedRotation(door.Def, facing);

        public static bool CannotFaceSouth(string def) => All.Concat(Remote).Any(d => d.Def == def && d.CannotFaceSouth);

        public static Rot4 PlacedRotation(string def, Rot4 rotation) => CannotFaceSouth(def) && rotation == Rot4.South ? Rot4.North : rotation;

        // Cells of the 3x2 thick blast door at each rotation, as offsets from its placement cell, worked by hand from
        // GenAdj.AdjustForRotation: an even depth shifts the rect one cell back for South (z) and West (x).
        public static string ThickFootprint(Rot4 rotation) {
            if (rotation == Rot4.North) return "-1,0 -1,1 0,0 0,1 1,0 1,1";
            if (rotation == Rot4.East) return "0,-1 0,0 0,1 1,-1 1,0 1,1";
            if (rotation == Rot4.South) return "-1,-1 -1,0 0,-1 0,0 1,-1 1,0";
            return "-1,-1 -1,0 -1,1 0,-1 0,0 0,1";
        }

        public static readonly Rot4[] Sides = { Rot4.North, Rot4.East, Rot4.South, Rot4.West };

        public static IEnumerable<DoorFact> Family(params string[] defs) => All.Where(d => defs.Contains(d.Def));

        public static DoorFact Of(string def) => All.First(d => d.Def == def);

        public static IEnumerable<DoorFact> Large => All.Where(d => d.Width > 1);

        // Cells held by a door of this width at this rotation, as offsets from its placement cell, worked by hand from GenAdj.AdjustForRotation:
        // an even width shifts the rect one cell back for East and South (and for North before rotation), an odd width is centered.
        public static string Footprint(int width, Rot4 rotation) {
            if (width == 1) return "0,0";
            if (width == 2) {
                if (rotation == Rot4.North) return "0,0 1,0";
                if (rotation == Rot4.East) return "0,-1 0,0";
                if (rotation == Rot4.South) return "-1,0 0,0";
                return "0,0 0,1";
            }
            return rotation.IsHorizontal ? "0,-1 0,0 0,1" : "-1,0 0,0 1,0";
        }

        public static Rot4 ExpectedRotation(DoorFact door, Rot4 facing, Rot4 requested) {
            if (door.Width == 1) return facing.IsHorizontal ? Rot4.East : Rot4.North;
            return PlacedRotation(door.Def, requested);
        }

        public static string Sorted(string cells) =>
            string.Join(" ", cells.Split(' ').Select(c => c.Split(',')).OrderBy(a => int.Parse(a[0])).ThenBy(a => int.Parse(a[1])).Select(a => a[0] + "," + a[1]));
    }
}
