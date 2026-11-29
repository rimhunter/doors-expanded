using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class ModLoads
    {
        const string PackageId = "rimhunter.doorsexpanded";
        const string HarmonyId = "rimworld.jecrell.doorsexpanded";

        static readonly Dictionary<string, string> ThingClasses = new Dictionary<string, string> {
            ["PH_DoorDouble"] = "DoorsExpanded.Building_DoorExpanded",
            ["PH_DoorTriple"] = "DoorsExpanded.Building_DoorExpanded",
            ["PH_DoorJail"] = "DoorsExpanded.Building_DoorExpanded",
            ["HeronCurtainTribal"] = "DoorsExpanded.Building_DoorExpanded",
            ["HeronCurtainTribalDouble"] = "DoorsExpanded.Building_DoorExpanded",
            ["HeronCurtainTribalTriple"] = "DoorsExpanded.Building_DoorExpanded",
            ["PH_GateDoubleThick"] = "DoorsExpanded.Building_DoorExpanded",
            ["PH_AutodoorDouble"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_AutodoorTriple"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_DoorBlastSingle"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_DoorBlastDoor"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_DoorThickBlastDoor"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_DoorRemoteSingle"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_DoorRemoteDouble"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_DoorRemoteTriple"] = "DoorsExpanded.Building_DoorRemote",
            ["PH_DoorButton"] = "DoorsExpanded.Building_DoorRemoteButton",
            ["PH_DoorLever"] = "DoorsExpanded.Building_DoorRemoteButton",
            ["HeronInvisibleDoor"] = "DoorsExpanded.Building_DoorRegionHandler",
        };

        static readonly string[] ResearchProjects = {
            "ProjectHeron_Curtains", "ProjectHeron_PrisonDoors", "ProjectHeron_RemoteDoors", "ProjectHeron_Gates", "ProjectHeron_BlastDoors",
        };

        static readonly string[] Sounds = {
            "HeronGarageOpen", "HeronGarageClose", "HeronCurtainOpen", "HeronCurtainClose",
            "HeronJailDoorOpen", "HeronJailDoorClose", "HeronBlastDoorOpen", "HeronBlastDoorClose",
        };

        const string PatchedMethods =
            "RimWorld.Blueprint.SpawnSetup, " +
            "RimWorld.Designator_Place.HandleRotation, " +
            "RimWorld.FloatMenuOptionProvider_WorkGivers.GetWorkGiverOption, " +
            "RimWorld.StatWorker_ContainmentStrength.CalculateDoorStats, " +
            "Verse.DesignatorUtility.GUIDoRotationControls, " +
            "Verse.GhostDrawer.DrawGhostThing, " +
            "Verse.GhostUtility.GhostGraphicFor, " +
            "Verse.Thing.DrawAt";

        [Scenario("startup-loads-mod-content-with-no-errors", MapSize = 40)]
        static void LoadsContent(ScenarioContext s) {
            s.Check(Current.ProgramState == ProgramState.Playing, "the game should reach a map");
            s.Check(Find.CurrentMap == s.Map, "the scenario map should be the current map");

            var running = LoadedModManager.RunningModsListForReading.Select(m => m.PackageId).ToList();
            s.Check(running.Contains(PackageId), "the mod " + PackageId + " should be running; the running mods are: " + string.Join(", ", running));

            foreach (var pair in ThingClasses) {
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(pair.Key);
                s.Check(def != null, "the thing " + pair.Key + " should be loaded");
                s.AreEqual(pair.Value, def?.thingClass?.FullName, "the thing class of " + pair.Key);
            }

            s.AreEqual("", string.Join(",", ResearchProjects.Where(n => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(n) == null)), "the research projects that did not load");
            s.Check(DefDatabase<ResearchTabDef>.GetNamedSilentFail("Heron_ResearchTab") != null, "the research tab Heron_ResearchTab should be loaded");
            var job = DefDatabase<JobDef>.GetNamedSilentFail("PH_UseRemoteButton");
            s.Check(job != null, "the job PH_UseRemoteButton should be loaded");
            s.AreEqual("DoorsExpanded.JobDriver_UseRemoteButton", job?.driverClass?.FullName, "the driver class of job PH_UseRemoteButton");
            var giver = DefDatabase<WorkGiverDef>.GetNamedSilentFail("PH_UseRemoteButton");
            s.Check(giver != null, "the work giver PH_UseRemoteButton should be loaded");
            s.AreEqual("DoorsExpanded.WorkGiver_UseRemoteButton", giver?.giverClass?.FullName, "the giver class of work giver PH_UseRemoteButton");
            s.AreEqual("", string.Join(",", Sounds.Where(n => DefDatabase<SoundDef>.GetNamedSilentFail(n) == null)), "the sounds that did not load");

            var patched = Harmony.GetAllPatchedMethods()
                .Where(m => {
                    var info = Harmony.GetPatchInfo(m);
                    return info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers).Any(p => p.owner == HarmonyId);
                })
                .Select(m => m.DeclaringType.FullName + "." + m.Name)
                .OrderBy(n => n, System.StringComparer.Ordinal);
            s.AreEqual(PatchedMethods, string.Join(", ", patched), "the methods patched by " + HarmonyId);

            s.RequireNoLogErrors();
            s.RequireNoPlayerLogErrors();
        }

        [Scenario("startup-placement-ghosts-keep-the-door-art-of-a-door-and-the-icon-of-a-vanilla-door", MapSize = 30)]
        static void GhostGraphics(ScenarioContext s) {
            var expected = new Dictionary<string, string> {
                ["PH_DoorBlastDoor"] = "Verse.Graphic_Multi",
                ["PH_DoorThickBlastDoor"] = "Verse.Graphic_Multi",
                ["Door"] = "Verse.Graphic_Single",
                ["Autodoor"] = "Verse.Graphic_Single",
            };
            var actual = new Dictionary<string, string>();
            foreach (var name in expected.Keys) {
                var def = ScenarioContext.Def(name);
                var ghost = GhostUtility.GhostGraphicFor(def.graphic, def, UnityEngine.Color.white);
                actual[name] = ghost?.GetType().FullName;
            }
            foreach (var pair in expected)
                s.AreEqual(pair.Value, actual[pair.Key], "the class of the placement ghost graphic of " + pair.Key);
            s.RequireNoLogErrors();
        }
    }
}
