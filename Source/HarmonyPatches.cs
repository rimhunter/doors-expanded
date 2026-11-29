//#define PATCH_CALL_REGISTRY

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Xml;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DoorsExpanded
{
    // This is a separate class from HarmonyPatches in case any other mod wants to patch transpilers in HarmonyPatches.
    // If those transpilers were in the same class, the static constructor would run before any patching of said transpilers
    // could be done, which makes such patching too late.
    [StaticConstructorOnStartup]
    public static class HarmonyPatchesOnStartup
    {
        static HarmonyPatchesOnStartup()
        {
            HarmonyPatches.Patches();
        }
    }

    // TODO: Reorganize this into multiple classes/files and use Harmony attribute-based patch classes.
    public static class HarmonyPatches
    {
        internal static Harmony harmony = new Harmony("rimworld.jecrell.doorsexpanded");

        public static void Patches()
        {
            foreach (var method in typeof(HarmonyPatches).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                var target = method.GetCustomAttribute<PatchTargetAttribute>();
                if (target is null)
                    continue;
                var original = AccessTools.Method(target.Type, target.Method)
                    ?? throw new MissingMethodException(target.Type.FullName, target.Method);
                Patch(original,
                    prefix: target.Kind == PatchKind.Prefix ? method.Name : null,
                    postfix: target.Kind == PatchKind.Postfix ? method.Name : null,
                    transpiler: target.Kind == PatchKind.Transpiler ? method.Name : null);
            }
        }

        private static void Patch(MethodInfo original, string prefix = null, string postfix = null, string transpiler = null,
            string transpilerRelated = null, int priority = Priority.Normal, string[] before = null, string[] after = null,
            bool? debug = null)
        {
            harmony.Patch(original,
                NewHarmonyMethod(prefix, priority, before, after, debug),
                NewHarmonyMethod(postfix, priority, before, after, debug),
                NewHarmonyMethod(transpiler, priority, before, after, debug));
        }

        private static HarmonyMethod NewHarmonyMethod(string methodName, int priority, string[] before, string[] after, bool? debug)
        {
            if (methodName is null)
                return null;
            return new HarmonyMethod(AccessTools.Method(typeof(HarmonyPatches), methodName), priority, before, after, debug);
        }

        private static bool IsDoorExpandedDef(Def def) =>
            def is ThingDef thingDef && typeof(Building_DoorExpanded).IsAssignableFrom(thingDef.thingClass);

        private static bool IsVanillaDoorDef(Def def) =>
            def is ThingDef thingDef && typeof(Building_Door).IsAssignableFrom(thingDef.thingClass);


        // DesignatorUtility.GUIDoRotationControls
        [PatchTarget(typeof(DesignatorUtility), nameof(DesignatorUtility.GUIDoRotationControls), PatchKind.Prefix)]
        public static void DoorExpandedGuiRotationControlsPrefix(Rot4 rot, ref Action<Rot4> rotSetter)
        {
            var originalSetter = rotSetter;
            rotSetter = newRot =>
            {
                if (Find.DesignatorManager.SelectedDesignator is Designator_Place designatorPlace)
                {
                    var rotDirection = newRot == rot.Rotated(RotationDirection.Clockwise)
                        ? RotationDirection.Clockwise
                        : RotationDirection.Counterclockwise;
                    DoorExpandedRotateAgainIfNeeded(designatorPlace, ref newRot, rotDirection);
                }
                originalSetter(newRot);
            };
        }

        // Designator_Place.HandleRotation
        [PatchTarget(typeof(Designator_Place), "HandleRotation", PatchKind.Postfix)]
        public static void DoorExpandedHandleRotationPostfix(Designator_Place __instance, ref Rot4 ___placingRot,
            RotationDirection dir)
        {
            DoorExpandedRotateAgainIfNeeded(__instance, ref ___placingRot, dir);
        }

        private static void DoorExpandedRotateAgainIfNeeded(Designator_Place designatorPlace, ref Rot4 placingRot,
              RotationDirection rotDirection)
        {
            // If placingRot is South and rotatesSouth is false, rotate again.
            if (placingRot == Rot4.South && designatorPlace.PlacingDef.GetDoorExpandedProps() is { rotatesSouth: false })
            {
                placingRot.Rotate(rotDirection);
            }
        }

        // GhostDrawer.DrawGhostThing
        [PatchTarget(typeof(GhostDrawer), nameof(GhostDrawer.DrawGhostThing), PatchKind.Transpiler)]
        public static IEnumerable<CodeInstruction> DoorExpandedDrawGhostThingTranspiler(
            IEnumerable<CodeInstruction> instructions) =>
            instructions.MethodReplacer(
                AccessTools.Method(typeof(Graphic), nameof(Graphic.DrawFromDef)),
                AccessTools.Method(typeof(HarmonyPatches), nameof(DoorExpandedDrawGhostGraphicFromDef)));

        private static void DoorExpandedDrawGhostGraphicFromDef(Graphic graphic, Vector3 loc, Rot4 rot, ThingDef thingDef,
            float extraRotation)
        {
            if (thingDef.GetDoorExpandedProps() is { } doorExProps)
            {
                // Always delegate door expanded graphics to our custom code.
                for (var i = 0; i < 2; i++)
                {
                    Building_DoorExpanded.Draw(thingDef, doorExProps, graphic, loc, rot, openPct: 0, flipped: i != 0);
                    if (doorExProps.singleDoor)
                        break;
                }
            }
            else
            {
                // extraRotation is always 0.
                graphic.DrawFromDef(loc, rot, thingDef, extraRotation);
            }
        }

        // GhostUtility.GhostGraphicFor
        [PatchTarget(typeof(GhostUtility), nameof(GhostUtility.GhostGraphicFor), PatchKind.Transpiler)]
        public static IEnumerable<CodeInstruction> DoorExpandedGhostGraphicForTranspiler(
            IEnumerable<CodeInstruction> instructions)
        {
            // One consequence of the patch to ThingDef.IsDoor to include door expanded defs is that
            // GhostUtility.GhostGraphicFor can now return a graphic that our patch for GhostDrawer.DrawGhostThing
            // doesn't work with (it returns a Graphic_Single based off thingDef.uiIconPath rather than Graphic_Multi
            // based off thingDef.graphic). So we need to patch GhostDrawer.DrawGhostThing as well.
            // For door expanded, we always want to return a Graphic_Multi based off thingDef.graphic.

            // This transforms the following code:
            //  if (... || thingDef.IsDoor)
            // into:
            //  if (... || (thingDef.IsDoor && !IsDoorExpandedDef(thingDef))

            var methodof_ThingDef_IsDoor = AccessTools.PropertyGetter(typeof(ThingDef), nameof(ThingDef.IsDoor));
            var instructionList = instructions.AsList();

            var isDoorIndex = instructionList.FindIndex(instr => instr.Calls(methodof_ThingDef_IsDoor));
            // Assume prev instruction is ldarg(.s) or ldloc(.s) for thingDef argument.
            var thingDefLoad = instructionList[isDoorIndex - 1];
            // Assume the next brfalse(.s) operand is a label that skips the Graphic_Single code path.
            var skipGraphicSingleBranchIndex = instructionList.FindIndex(isDoorIndex + 1,
                instr => instr.IsBrfalse());
            var skipGraphicSingleLabel = (Label)instructionList[skipGraphicSingleBranchIndex].operand;
            // Note: Not using SafeInsertRange, since we want labels to stay at skipGraphicSingleBranchIndex + 1.
            instructionList.InsertRange(skipGraphicSingleBranchIndex + 1, new[]
            {
                thingDefLoad.Clone(),
                new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(HarmonyPatches), nameof(IsDoorExpandedDef))),
                new CodeInstruction(OpCodes.Brtrue, skipGraphicSingleLabel),
            });

            return instructionList;
        }

        // Blueprint.SpawnSetup
        [PatchTarget(typeof(Blueprint), nameof(Blueprint.SpawnSetup), PatchKind.Prefix)]
        public static void DoorExpandedBlueprintSpawnSetupPrefix(Blueprint __instance, Map map)
        {
            ref var blueprint = ref __instance;
            // This needs to be a prefix (as opposed to a postfix), since Thing.SpawnSetup has logic which depends on rotation.
            if (blueprint.def.entityDefToBuild is ThingDef thingDef &&
                thingDef.GetDoorExpandedProps() is { } doorExProps)
            {
                // Historical note: following notes used to be the case, but RW 1.3 changed ThingDefGenerator_Buildings such that
                // blueprint defs now inherit their drawerType from the non-blueprint def (except for the now-redundant Building_Door
                // blueprint case which is always RealTime, even though vanilla doors should already RealTime drawerType).
                // Thus we no longer need to fix drawerType, and now this patch only fixes rotation.

                // ThingDefGenerator_Buildings.NewBlueprintDef_Thing configures generated blueprint defs such that their
                // def.drawerType is MapMeshAndRealTime. This means that they have both a "update-when-needed" drawing that
                // calls the Print method (MapMesh), and an "update-on-tick" drawing that calls the Draw method (RealTime).
                // All our custom graphics for door expanded are done in the Draw method, so we must use RealTimeOnly mode.
                // For build blueprints, it special cases any def with Building_Door thingClass, such that their blueprint's
                // def.drawerType is RealtimeOnly. However, it doesn't special case def.drawerType for (re)install blueprints,
                // since they're not (re)installable by default.
                // We need this special casing for both build and (re)install blueprints of Building_DoorExpanded
                // (which doesn't inherit Building_Door), the latter is needed in case any door expanded are (re)installable.
                // This could be done in a harmony patch that is applied before ThingDefGenerator_Buildings runs
                // (must happen before StaticConstructorOnStartup) and would be more efficient, but it's easier to patch here
                // in SpawnSetup and Draw (see below) and any performance cost is negligible.
                //blueprint.def.drawerType = DrawerType.RealtimeOnly;

                // Non-1x1 rotations change the footprint of the blueprint, so this needs to be done before that footprint
                // is cached in various ways in base.SpawnSetup, including in BlueprintGrid.
                // Fortunately once rotated, no further non-1x1 rotations will change the footprint further.
                var rotation = Building_DoorExpanded.DoorRotationAt(thingDef, doorExProps, blueprint.Position, blueprint.Rotation, map);
                blueprint.Position = Building_DoorExpanded.PositionKeepingCells(thingDef, blueprint.Position, blueprint.Rotation, rotation);
                blueprint.Rotation = rotation;
            }
            else if (blueprint is Blueprint_Install && IsVanillaDoorDef(blueprint.def.entityDefToBuild))
            {
                // Since it's convenient to do so, we'll also "fix" (re)install blueprints for Building_Door thingClass,
                // in case another mod makes them (re)installable.
                blueprint.def.drawerType = DrawerType.RealtimeOnly;
            }
        }

        // ThingWithComps.Draw
        // Blueprint.Draw no longer exists since RW 1.3+, so we patch Thing.DrawAt, which is called for RealtimeOnly drawerType.
        // We can't just use a custom Blueprint subclass with overriden Draw, since ThingDefGenerator_Buildings hardcodes
        // Blueprint_Install for (re)install blueprints.
        [PatchTarget(typeof(Thing), "DrawAt", PatchKind.Prefix)]
        public static bool DoorExpandedThingDrawAtPrefix(Thing __instance)
        {
            if (__instance is Blueprint blueprint)
            {
                if (blueprint.def.entityDefToBuild is ThingDef thingDef &&
                    thingDef.GetDoorExpandedProps() is { } doorExProps)
                {
                    // Always delegate door expanded graphics to our custom code.
                    var drawPos = blueprint.DrawPos;
                    var rotation = blueprint.Rotation;
                    rotation = Building_DoorExpanded.DoorRotationAt(thingDef, doorExProps, blueprint.Position, rotation, blueprint.Map);
                    blueprint.Rotation = rotation;
                    var graphic = blueprint.Graphic;
                    for (var i = 0; i < 2; i++)
                    {
                        Building_DoorExpanded.Draw(thingDef, doorExProps, graphic, drawPos, rotation, openPct: 0, flipped: i != 0);
                        if (doorExProps.singleDoor)
                            break;
                    }
                    Comps_PostDraw(blueprint, emptyObjArray);
                    return false;
                }
                else if (blueprint is Blueprint_Install && IsVanillaDoorDef(blueprint.def.entityDefToBuild))
                {
                    // Since it's convenient to do so, we'll also "fix" (re)install blueprints for Building_Door thingClass,
                    // in case another mod makes them (re)installable.
                    blueprint.Rotation = DoorUtility.DoorRotationAt(blueprint.Position, blueprint.Map, false);
                }
            }
            return true;
        }

        private static readonly FastInvokeHandler Comps_PostDraw =
            HarmonyLib.MethodInvoker.GetHandler(AccessTools.Method(typeof(ThingWithComps), "Comps_PostDraw"));
        private static readonly object[] emptyObjArray = Array.Empty<object>();


        // FloatMenuOptionProvider_WorkGivers.GetWorkGiverOption
        [PatchTarget(typeof(FloatMenuOptionProvider_WorkGivers), "GetWorkGiverOption", PatchKind.Postfix)]
        public static void DoorRemoteWorkGiverOptionPostfix(WorkGiverDef workGiver, LocalTargetInfo target,
            ref FloatMenuOption __result)
        {
            // Workaround to remove the "Prioritize" prefix for the remote press/flip job in the float menu.
            if (__result is not { action: not null } || workGiver.Worker is not WorkGiver_UseRemoteButton scanner || !target.HasThing)
                return;
            var thing = target.Thing;
            var gerund = scanner.PostProcessedGerund(JobMaker.MakeJob(HeronDefOf.PH_UseRemoteButton, thing));
            var gamePrefix = "PrioritizeGeneric".Translate(gerund, thing.Label).CapitalizeFirst().ToString();
            var replacement = "PH_UseButtonOrLever".Translate(thing.Label).CapitalizeFirst().ToString();
            if (!FloatMenuLabel.TryReplacePrefix(__result.Label, gamePrefix, replacement, out var label))
            {
                Log.ErrorOnce($"Doors Expanded: the float menu option \"{__result.Label}\" does not start with the game's text " +
                    $"\"{gamePrefix}\"", unchecked(thing.def.defName.GetHashCode() ^ 0x5d0e5));
                return;
            }
            __result.Label = label;
        }

        // StatWorker_ContainmentStrength.CalculateDoorStats
        // The game counts a door only through a one-cell portal region that touches both the room and a region outside it.
        // Each cell of a door is its own portal region, so a door two cells deep (the 3x2 blast door) is never counted.
        // This counts such a door of this mod when any of its cells leads out of the room, then recomputes the outputs the way the game does.
        [PatchTarget(typeof(StatWorker_ContainmentStrength), "CalculateDoorStats", PatchKind.Postfix)]
        public static void DoorExpandedContainmentDoorStatsPostfix(Room room, ref int doorCount, ref float avgDoorHp, ref bool doorBreach)
        {
            var doors = new HashSet<Building_Door>();
            var deepDoorAdded = false;
            foreach (var region in room.Regions)
            {
                foreach (var link in region.links)
                {
                    var portal = link.GetOtherRegion(region);
                    if (portal.type != RegionType.Portal || portal.door is not { } door || doors.Contains(door))
                        continue;
                    if (LeadsOutOfRoom(portal, door, room))
                        doors.Add(door);
                    else if (door is Building_DoorExpanded && DoorPortals(door).Any(other => LeadsOutOfRoom(other, door, room)))
                    {
                        doors.Add(door);
                        deepDoorAdded = true;
                    }
                }
            }
            if (!deepDoorAdded)
                return;
            doorCount = doors.Count;
            avgDoorHp = 0f;
            doorBreach = false;
            foreach (var door in doors)
            {
                if (door.ContainmentBreached)
                {
                    doorBreach = true;
                    avgDoorHp = 0f;
                }
                else if (!doorBreach)
                {
                    avgDoorHp += door.HitPoints;
                }
            }
        }

        private static IEnumerable<Region> DoorPortals(Building_Door door) =>
            door.OccupiedRect().Cells.Select(cell => cell.GetRegion(door.Map, RegionType.Portal)).Where(region => region is not null).Distinct();

        private static bool LeadsOutOfRoom(Region portal, Building_Door door, Room room)
        {
            foreach (var link in portal.links)
            {
                if (LeadsOut(link.RegionA) || LeadsOut(link.RegionB))
                    return true;
            }
            return false;

            bool LeadsOut(Region other) => other != portal && other.door != door && other.Room != room;
        }
    }
}
