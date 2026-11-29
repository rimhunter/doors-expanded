using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class SaveReload
    {
        sealed class Slot
        {
            public DoorFact Door;
            public Rot4 Facing;
            public IntVec3 Center;
            public string Remote;
            public bool HeldOpen;

            public int Thickness => Door.Def == "PH_DoorThickBlastDoor" ? 2 : 1;
            public string What => Door.Def + " in the ring at " + Center + " with its door facing " + Facing.ToStringHuman();
        }

        const int SlotStep = 12;

        // One of every door type of the original's 1.5 build (DoorFacts) in a ring of walls on a 4 by 4 grid. The remote double door is linked
        // to a lever that holds it open, the 3x2 blast door to a button and secured remotely, the double door held open by its own command.
        static List<Slot> Layout(ScenarioContext s) {
            var plain = DoorFacts.All.Concat(DoorFacts.Remote.Where(d => new[] { "PH_DoorRemoteSingle", "PH_DoorRemoteTriple", "PH_DoorBlastSingle", "PH_DoorBlastDoor" }.Contains(d.Def))).ToList();
            var slots = new List<Slot> {
                new Slot { Door = DoorFacts.RemoteOf("PH_DoorRemoteDouble"), Facing = Rot4.North, Remote = RemoteRig.LeverDef },
                new Slot { Door = DoorFacts.RemoteOf("PH_DoorThickBlastDoor"), Facing = Rot4.North, Remote = RemoteRig.ButtonDef },
            };
            for (var i = 0; i < plain.Count; i++)
                slots.Add(new Slot { Door = plain[i], Facing = DoorFacts.Sides[i % 4], HeldOpen = plain[i].Def == "PH_DoorDouble" });
            for (var i = 0; i < slots.Count; i++)
                slots[i].Center = s.Cell((i % 4) * SlotStep - SlotStep * 3 / 2, SlotStep * 3 / 2 - (i / 4) * SlotStep);
            return slots;
        }

        // The doorway the layout leaves for a door of this width and depth in the wall on the facing side of a ring around a 5x5 room.
        static string Opening(Slot slot) {
            var w = slot.Door.Width;
            var t = slot.Thickness;
            var half = (w - 1) / 2;
            var c = slot.Center;
            CellRect rect;
            switch (slot.Facing.AsInt) {
                case 0: rect = new CellRect(c.x - half, c.z + 3, w, t); break;
                case 2: rect = new CellRect(c.x - half, c.z - 2 - t, w, t); break;
                case 1: rect = new CellRect(c.x + 3, c.z - half, t, w); break;
                default: rect = new CellRect(c.x - 2 - t, c.z - half, t, w); break;
            }
            return DoorRing.Offsets(rect.Cells, c);
        }


        static Command_Toggle Toggle(Thing thing, string key) {
            var label = key.Translate().ToString();
            return thing.GetGizmos().OfType<Command_Toggle>().FirstOrDefault(g => g.defaultLabel == label);
        }

        static Building_Door DoorAt(ScenarioContext s, Slot slot) {
            var area = CellRect.CenteredOn(slot.Center, 6);
            var found = s.Map.listerThings.ThingsOfDef(ScenarioContext.Def(slot.Door.Def)).Where(t => area.Contains(t.Position)).ToList();
            if (found.Count != 1) throw new ScenarioFailure("there should be exactly one " + slot.What + ", found " + found.Count);
            return (Building_Door)found[0];
        }

        static Building RemoteAt(ScenarioContext s, Slot slot) {
            var area = CellRect.CenteredOn(slot.Center, 6);
            var found = s.Map.listerThings.ThingsOfDef(ScenarioContext.Def(slot.Remote)).Where(t => area.Contains(t.Position)).ToList();
            if (found.Count != 1) throw new ScenarioFailure("there should be exactly one " + slot.Remote + " by " + slot.What + ", found " + found.Count);
            return (Building)found[0];
        }

        static void CheckSlot(ScenarioContext s, Slot slot, string when) {
            var door = DoorAt(s, slot);
            var what = slot.What + " " + when;
            var cells = CellRect.CenteredOn(slot.Center, 6).Cells.Where(c => c.GetThingList(s.Map).Contains(door));
            s.AreEqual(Opening(slot), DoorRing.Offsets(cells, slot.Center), "the cells (offsets from the ring center) of " + what);
            if (slot.Door.Width > 1)
                s.AreEqual(DoorFacts.PlacedRotation(slot.Door, slot.Facing).ToStringHuman(), door.Rotation.ToStringHuman(), "the rotation of " + what);
            var room = CellRect.CenteredOn(slot.Center, 2);
            var holes = DoorRing.Holes(s.Map, room, slot.Thickness, door, e => e.def.defName == "Wall");
            s.AreEqual("", DoorRing.Offsets(holes, slot.Center), "cells with no wall and no door in the ring of " + what);
            var shouldBeOpen = slot.HeldOpen || slot.Remote == RemoteRig.LeverDef;
            s.AreEqual(shouldBeOpen, door.Open, "the open state of " + what);
            var hold = Toggle(door, "CommandToggleDoorHoldOpen");
            s.Check(hold != null, what + " should offer \"" + "CommandToggleDoorHoldOpen".Translate() + "\"; commands: " + RemoteRig.GizmoLabels(door));
            if (hold != null) s.AreEqual(shouldBeOpen, hold.isActive(), "the hold-open state shown by " + what);
            if (slot.Remote == null) return;
            var remote = RemoteAt(s, slot);
            s.Check(RemoteRig.HasDisconnect(door), what + " should offer \"" + "PH_ButtonDisconnect".Translate() + "\", being linked to " + slot.Remote);
            s.Check(RemoteRig.UseGizmo(remote) is { Disabled: false }, "the \"Use\" command of " + slot.Remote + " should be enabled, its door being linked, " + when + "; commands: " + RemoteRig.GizmoLabels(remote));
            var on = remote.Graphic.path == RemoteRig.Graphics[slot.Remote].On;
            s.AreEqual(slot.Remote == RemoteRig.LeverDef, on, "whether " + slot.Remote + " shows its on graphic " + when);
            var secured = Toggle(door, "PH_RemoteDoorSecuredRemotely");
            var shouldBeSecured = slot.Remote == RemoteRig.ButtonDef;
            s.Check(secured != null, what + " should offer \"" + "PH_RemoteDoorSecuredRemotely".Translate() + "\"; commands: " + RemoteRig.GizmoLabels(door));
            if (secured != null) s.AreEqual(shouldBeSecured, secured.isActive(), "the secured-remotely state shown by " + what);
            s.AreEqual(shouldBeSecured, door.IsForbidden(Faction.OfPlayer), "whether " + what + " is forbidden to the colony");
        }

        static void Press(ScenarioContext s, Slot slot, bool expectOpen, string when) {
            var door = DoorAt(s, slot);
            var remote = RemoteAt(s, slot);
            var gizmo = RemoteRig.UseGizmo(remote) as Command_Toggle;
            if (gizmo == null || gizmo.Disabled) {
                s.Fail(slot.Remote + " should offer an enabled \"" + RemoteRig.UseLabel(remote) + "\" " + when + "; commands: " + RemoteRig.GizmoLabels(remote));
                return;
            }
            var graphics = RemoteRig.Graphics[slot.Remote];
            var wasOn = remote.Graphic.path == graphics.On;
            gizmo.toggleAction();
            var pressed = s.RunUntil(() => (remote.Graphic.path == graphics.On) != wasOn, RemoteRig.UseMaxTicks);
            s.Check(pressed, "a colonist should use " + slot.Remote + " within " + RemoteRig.UseMaxTicks + " ticks " + when);
            s.RunUntil(() => door.Open == expectOpen, RemoteRig.CloseMaxTicks);
            s.Tick(RemoteRig.HeldTicks);
            s.AreEqual(expectOpen, door.Open, "the open state of " + slot.What + " " + RemoteRig.HeldTicks + " ticks after its " + slot.Remote + " was used " + when);
        }

        static void Setup(ScenarioContext s, List<Slot> slots) {
            foreach (var slot in slots) {
                if (slot.Remote != null) {
                    var rig = RemoteRig.Build(s, slot.Door, slot.Facing, slot.Center);
                    var remote = slot.Remote == RemoteRig.LeverDef ? rig.Lever : rig.Button;
                    rig.Link(remote);
                    if (slot.Remote == RemoteRig.LeverDef) {
                        if (!rig.PressByCommand(rig.Lever, out var failure)) s.Fail("the colonist's use of the lever before the save: " + failure);
                        s.Tick(RemoteRig.HeldTicks);
                    }
                    else {
                        var secure = Toggle(rig.Door, "PH_RemoteDoorSecuredRemotely") ?? throw new ScenarioFailure(slot.What + " offers no \"Secured remotely\"");
                        secure.toggleAction();
                    }
                    continue;
                }
                var ring = DoorRing.Build(s, slot.Door.Def, slot.Facing, DoorFacts.PlacedRotation(slot.Door, slot.Facing), slot.Door.Stuff, slot.Center);
                if (slot.HeldOpen) {
                    var hold = Toggle(ring.Door, "CommandToggleDoorHoldOpen") ?? throw new ScenarioFailure(slot.What + " offers no \"Hold open\"");
                    hold.toggleAction();
                    var walk = ring.SendIn(slot.Facing, new[] { Walker.Colonist }).Single();
                    if (!walk.StandsAtDestination) s.Fail("a colonist should walk into the room through " + slot.What + " before the save: " + walk);
                    ring.Close();
                }
            }
            // The game joins conduits and consumers into power nets once per frame; the runner ticks within one frame.
            s.Map.powerNetManager.UpdatePowerNetsAndConnections_First();
            // A large door spawns before its walls and stands open until they hold it; one door cycle closes every door not held open.
            s.Tick(DoorRing.CycleTicks);
        }

        [Scenario("save-every-door-type-and-a-linked-button-and-lever-keep-their-cells-state-and-links-through-save-and-reload", MapSize = 80, MaxSeconds = 150,
            SaveWithMods = "{mod}", SetupInSaveLaunch = true, ReloadInSaveLaunch = true)]
        static void SaveAndReload(ScenarioContext s) {
            var slots = Layout(s);
            if (s.Stage == SaveStage.Setup) {
                Setup(s, slots);
                foreach (var slot in slots) CheckSlot(s, slot, "before the save");
                s.RequireNoLogErrors();
                return;
            }
            var when = s.Stage == SaveStage.ReloadedInSameLaunch ? "after a reload in the same game" : "after the save was loaded in a new launch of the game";
            s.Map.powerNetManager.UpdatePowerNetsAndConnections_First();
            foreach (var slot in slots) CheckSlot(s, slot, when);
            var lever = slots.Single(x => x.Remote == RemoteRig.LeverDef);
            Press(s, lever, false, "(the first use " + when + ")");
            Press(s, lever, true, "(the second use " + when + ")");
            var button = slots.Single(x => x.Remote == RemoteRig.ButtonDef);
            Press(s, button, true, "(the first use " + when + ")");
            s.RequireNoLogErrors();
            s.RequireNoPlayerLogErrors();
        }
    }
}
