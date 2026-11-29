using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    sealed class RemoteRig : IDisposable
    {
        // The power net manager connects new conduits and consumers on the next map pre-tick, and the net turns consumers on when it ticks.
        const int PowerSettleTicks = 5;
        // A colonist finishes the walk it is on, takes the marked button as work or the ordered job, walks about 10 cells and waits 15 ticks.
        public const int UseMaxTicks = 2500;
        // Far past the longest time a door of this ticket stays open on its own: the unpowered blast door opens in 180 ticks
        // (45 / DoorOpenSpeed 0.25) and then waits the game's 110 ticks before it closes.
        public const int HeldTicks = 1500;
        // A door that closes while a colonist stands in it waits until it can, then closes; the colonist steps out within a few cells.
        public const int CloseMaxTicks = 600;

        public const string ButtonDef = "PH_DoorButton";
        public const string LeverDef = "PH_DoorLever";

        // texPath of the off and on graphics from the original's 1.5 Heron_RemoteDoorsAndButtons.xml.
        public static readonly Dictionary<string, (string Off, string On)> Graphics = new Dictionary<string, (string, string)> {
            [ButtonDef] = ("Things/Building/RemoteDoorButton/RemoteDoorButton_OFF", "Things/Building/RemoteDoorButton/RemoteDoorButton_ON"),
            [LeverDef] = ("Things/Building/RemoteDoorLever/RemoteDoorLever_OFF", "Things/Building/RemoteDoorLever/RemoteDoorLever_ON"),
        };

        static readonly FieldInfo TargeterAction = typeof(Targeter).GetField("action", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ScenarioFailure("the game's Targeter has no field action");
        static readonly FieldInfo TargeterParams = typeof(Targeter).GetField("targetParams", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new ScenarioFailure("the game's Targeter has no field targetParams");

        public ScenarioContext S { get; private set; }
        public DoorRing Ring { get; private set; }
        public DoorFact Fact { get; private set; }
        public Building Button { get; private set; }
        public Building Lever { get; private set; }
        public Pawn Colonist { get; private set; }
        public Building Battery { get; private set; }
        public Area_Allowed Area { get; private set; }

        public Building_Door Door => Ring.Door;

        public static RemoteRig Build(ScenarioContext s, DoorFact door, Rot4 facing, IntVec3? center = null) {
            var rig = new RemoteRig { S = s, Fact = door };
            rig.Ring = DoorRing.Build(s, door.Def, facing, DoorFacts.PlacedRotation(door, facing), door.Stuff, center);
            try {
                rig.Wire();
            }
            catch {
                rig.Dispose();
                throw;
            }
            return rig;
        }

        public IntVec3 OuterWallCell(int lateral) =>
            Ring.Center + Ring.Facing.FacingCell * (DoorRing.InteriorHalf + Ring.Thickness) + DoorRing.Lateral(Ring.Facing) * lateral;

        void Wire() {
            foreach (var wall in Ring.Walls.ToList())
                Ring.Track(S.SpawnBuilding("PowerConduit", wall.Position));
            var back = Ring.Facing.Opposite;
            var batteryCell = Ring.Center + back.FacingCell * (DoorRing.InteriorHalf + Ring.Thickness + 1);
            Battery = Ring.Track(S.SpawnBuilding("Battery", batteryCell, null, back.IsHorizontal ? Rot4.North : Rot4.East));
            var store = Battery.GetComp<CompPowerBattery>() ?? throw new ScenarioFailure("the battery has no CompPowerBattery");
            store.SetStoredEnergyPct(1f);
            Button = PlaceRemote(ButtonDef, 2);
            Lever = PlaceRemote(LeverDef, -2);
            Colonist = Ring.TrackPawn(S.SpawnColonist(Ring.Start(Ring.Facing, 0)));
            Restrict();
            // The game joins new conduits and consumers into power nets once per frame (Map.MapUpdate); the runner ticks within one frame.
            S.Map.powerNetManager.UpdatePowerNetsAndConnections_First();
            Ring.Close();
            S.Tick(PowerSettleTicks);
            foreach (var thing in new Thing[] { Door, Button, Lever }) {
                var power = ((ThingWithComps)thing).GetComp<CompPowerTrader>() ?? throw new ScenarioFailure(thing.def.defName + " has no CompPowerTrader");
                if (!power.PowerOn)
                    throw new ScenarioFailure(thing.def.defName + " should be powered by the charged battery through the conduits under the walls; its net: " +
                        (power.PowerNet == null ? "none" : "stored " + power.PowerNet.CurrentStoredEnergy() + ", gain " + power.PowerNet.CurrentEnergyGainRate()) +
                        ", the battery's net: " + (store.PowerNet == null ? "none" : "stored " + store.PowerNet.CurrentStoredEnergy() + ", batteries " + store.PowerNet.batteryComps.Count));
            }
        }

        void Restrict() {
            if (!S.Map.areaManager.TryMakeNewAllowed(out var area)) throw new ScenarioFailure("the map has no room for another allowed area");
            Area = area;
            for (var depth = 1; depth <= 3; depth++)
                for (var lateral = -4; lateral <= 4; lateral++)
                    area[OuterWallCell(lateral) + Ring.Facing.FacingCell * depth] = true;
            area[Button.Position] = true;
            area[Lever.Position] = true;
            Colonist.playerSettings.AreaRestrictionInPawnCurrentMap = area;
        }

        Building PlaceRemote(string defName, int lateral) {
            var cell = OuterWallCell(lateral);
            var wall = cell.GetEdifice(S.Map);
            if (wall?.def.defName != "Wall") throw new ScenarioFailure(defName + " should go on a wall of the ring at " + cell + ", but the edifice there is " + wall);
            var remote = Ring.Track(S.SpawnBuilding(defName, cell, null, Ring.Facing));
            var expected = cell + Ring.Facing.FacingCell;
            if (remote.InteractionCell != expected) throw new ScenarioFailure(defName + " interaction cell " + remote.InteractionCell + " should be " + expected + ", outside the ring");
            return remote;
        }

        static Command GizmoOf(Thing thing, string label) => thing.GetGizmos().OfType<Command>().FirstOrDefault(g => g.defaultLabel == label);

        public static string GizmoLabels(Thing thing) => string.Join(" | ", thing.GetGizmos().OfType<Command>().Select(g => g.defaultLabel));

        public static string UseLabel(Building remote) => "PH_UseButtonOrLever".Translate(remote.def.label).ToString();

        // The float menu option for the remote's work giver, as Harmony patch 7 labels it: the mod's PH_UseButtonOrLever key with the thing's label.
        public static string FloatMenuLabel(Building remote) => "PH_UseButtonOrLever".Translate(remote.Label).CapitalizeFirst().ToString();

        public static Command UseGizmo(Building remote) => GizmoOf(remote, UseLabel(remote));

        public static bool HasDisconnect(Building_Door door) => GizmoOf(door, "PH_ButtonDisconnect".Translate().ToString()) != null;

        public void Link(Building remote) => Link(Door, remote);

        public static void Link(Building_Door door, Building remote) {
            var label = "PH_ButtonConnect".Translate().ToString();
            var connect = GizmoOf(door, label) as Command_Action
                ?? throw new ScenarioFailure(door.def.defName + " shows no \"" + label + "\" command; its commands are: " + GizmoLabels(door));
            if (connect.Disabled) throw new ScenarioFailure(door.def.defName + " shows \"" + label + "\" disabled: " + connect.disabledReason);
            connect.action();
            var targeter = Find.Targeter;
            if (!targeter.IsTargeting) throw new ScenarioFailure("\"" + label + "\" on " + door.def.defName + " should start targeting");
            var parms = (TargetingParameters)TargeterParams.GetValue(targeter);
            var act = (Action<LocalTargetInfo>)TargeterAction.GetValue(targeter);
            if (!parms.CanTarget(new TargetInfo(remote))) throw new ScenarioFailure("the targeter started by \"" + label + "\" refuses " + remote.def.defName);
            act(new LocalTargetInfo(remote));
            targeter.StopTargeting();
        }

        public bool ShowsOn(Building remote) => remote.Graphic.path == Graphics[remote.def.defName].On;

        public bool ShowsOff(Building remote) => remote.Graphic.path == Graphics[remote.def.defName].Off;

        public int UseJobs => S.JobDefsOf(Colonist).Count(d => d == "PH_UseRemoteButton");

        public bool PressByCommand(Building remote, out string failure) {
            var gizmo = UseGizmo(remote) as Command_Toggle;
            if (gizmo == null) {
                failure = remote.def.defName + " shows no \"" + UseLabel(remote) + "\" toggle; its commands are: " + GizmoLabels(remote);
                return false;
            }
            if (gizmo.Disabled) {
                failure = remote.def.defName + " shows \"" + UseLabel(remote) + "\" disabled: " + gizmo.disabledReason + "; " + ColonistState();
                return false;
            }
            gizmo.toggleAction();
            return WaitForPress(remote, out failure);
        }

        public string ColonistState() =>
            "the colonist at " + Colonist.Position + (Colonist.Spawned ? "" : " not spawned") + (Colonist.Downed ? " downed" : "") + (Colonist.Dead ? " dead" : "") +
            (Colonist.InMentalState ? " in mental state " + Colonist.MentalStateDef.defName : "") + ", hediffs: " + string.Join(", ", Colonist.health.hediffSet.hediffs.Select(h => h.def.defName)) +
            ", job: " + Colonist.CurJobDef?.defName + ", the map's weather: " + S.Map.weatherManager.curWeather.defName + (Find.CurrentMap == S.Map ? "" : ", the current map is not the scenario's map") + ", conditions: " + string.Join(", ", S.Map.gameConditionManager.ActiveConditions.Select(c => c.def.defName)) +
            ", the remote's power: " + string.Join(", ", new[] { Button, Lever }.Where(b => b != null && !b.Destroyed).Select(b => b.def.defName + " " + (b.GetComp<CompPowerTrader>()?.PowerOn.ToString() ?? "none") + " " + b.HitPoints + "/" + b.MaxHitPoints));

        public List<FloatMenuOption> FloatMenuOn(Thing thing) {
            DoorRing.ShowMap(S);
            return FloatMenuMakerMap.GetOptions(new List<Pawn> { Colonist }, thing.TrueCenter(), out _);
        }

        public bool PressByFloatMenu(Building remote, out string failure) => PressByFloatMenu(remote, FloatMenuLabel(remote), out failure);

        public bool PressByFloatMenu(Building remote, string label, out string failure) {
            var options = FloatMenuOn(remote);
            var option = options.FirstOrDefault(o => o.Label == label);
            if (option == null || option.Disabled || option.action == null) {
                failure = "the colonist's float menu on " + remote.def.defName + " has no enabled option \"" + label + "\"; the options are: " + string.Join(" | ", options.Select(o => o.Label + (o.Disabled ? " (disabled)" : ""))) + "; " + ColonistState();
                return false;
            }
            option.action();
            return WaitForPress(remote, out failure);
        }

        bool WaitForPress(Building remote, out string failure) {
            var jobs = UseJobs;
            var wasOn = ShowsOn(remote);
            var pressed = S.RunUntil(() => ShowsOn(remote) != wasOn, UseMaxTicks);
            S.Tick(1);
            if (!pressed) {
                failure = "the colonist did not press " + remote.def.defName + " within " + UseMaxTicks + " ticks; " + ColonistState() + "; its jobs: " + string.Join(", ", S.JobDefsOf(Colonist));
                return false;
            }
            if (UseJobs != jobs + 1) {
                failure = "the press of " + remote.def.defName + " should come from one PH_UseRemoteButton job of the colonist; jobs went from " + jobs + " to " + UseJobs;
                return false;
            }
            failure = null;
            return true;
        }

        public void Dispose() {
            Ring?.Dispose();
            Area?.Delete();
        }
    }
}
