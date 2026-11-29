using System.Collections;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class DoorShots
    {
        const int RequestedCellsAcross = 12;
        const float MinChangedShare = 0.03f;
        const int ChannelStep = 24;

        static readonly (string Name, string Def, bool Remote)[] Families = {
            ("standard-double-door", "PH_DoorDouble", false),
            ("standard-triple-door", "PH_DoorTriple", false),
            ("curtain", "HeronCurtainTribalTriple", false),
            ("gate", "PH_GateDoubleThick", false),
            ("jail-door", "PH_DoorJail", false),
            ("autodoor", "PH_AutodoorDouble", true),
            ("remote-garage-door-with-lever", "PH_DoorRemoteDouble", true),
            ("blast-door", "PH_DoorThickBlastDoor", true),
        };

        static bool OnScreen(ScenarioContext s, IntVec3 cell) {
            var p = s.ScreenPixelOf(cell);
            return p.x > 40f && p.y > 40f && p.x < UnityEngine.Screen.width - 40f && p.y < UnityEngine.Screen.height - 120f;
        }

        static IEnumerator PlaceCamera(ScenarioContext s, IntVec3 cell, string name) {
            CameraJumper.TryHideWorld();
            for (var i = 0; i < 300 && WorldRendererUtility.WorldRendered; i++) yield return null;
            s.Check(!WorldRendererUtility.WorldRendered, name + ": the world view should be closed before the camera is placed");
            var placed = false;
            for (var attempt = 0; attempt < 10 && !placed; attempt++) {
                s.LookAt(cell, RequestedCellsAcross);
                yield return ScenarioContext.Frames(5);
                s.LookAt(cell, RequestedCellsAcross);
                yield return ScenarioContext.Frames(5);
                placed = OnScreen(s, cell);
            }
            s.Check(placed, name + ": the camera should show " + cell + " after being placed on it; it shows " + Find.CameraDriver.MapPosition);
        }

        static Rect DoorRect(ScenarioContext s, DoorRing ring) {
            var pixels = ring.DoorCells.Select(c => s.ScreenPixelOf(c)).ToList();
            var half = Mathf.Abs(s.ScreenPixelOf(ring.DoorCells[0] + IntVec3.East).x - pixels[0].x) / 2f;
            var xMin = pixels.Min(p => p.x) - half;
            var xMax = pixels.Max(p => p.x) + half;
            var yMin = pixels.Min(p => p.y) - half;
            var yMax = pixels.Max(p => p.y) + half;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        static float ChangedShare(ScenarioContext.Shot a, ScenarioContext.Shot b, Rect area) {
            var x0 = Mathf.Max(0, (int)area.xMin);
            var x1 = Mathf.Min(a.Image.Width, (int)area.xMax);
            var y0 = Mathf.Max(0, (int)area.yMin);
            var y1 = Mathf.Min(a.Image.Height, (int)area.yMax);
            var changed = 0;
            var total = 0;
            for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++) {
                    var p = a.Image.Pixel(x, y);
                    var q = b.Image.Pixel(x, y);
                    total++;
                    if (Mathf.Abs(p.Item1 - q.Item1) > ChannelStep || Mathf.Abs(p.Item2 - q.Item2) > ChannelStep || Mathf.Abs(p.Item3 - q.Item3) > ChannelStep) changed++;
                }
            return total == 0 ? 0f : changed / (float)total;
        }

        static void HoldOpen(ScenarioContext s, DoorRing ring) {
            var label = "CommandToggleDoorHoldOpen".Translate().ToString();
            var hold = ring.Door.GetGizmos().OfType<Command_Toggle>().FirstOrDefault(g => g.defaultLabel == label)
                ?? throw new ScenarioFailure(ring.DefName + " shows no \"" + label + "\" command");
            hold.toggleAction();
            ring.Door.StartManualOpenBy(null);
            s.RunUntil(() => ring.Door.Open, 600);
            s.Tick(300);
        }

        static IEnumerator Compare(ScenarioContext s, DoorRing ring, string name, ScenarioContext.Shot closed, ScenarioContext.Shot open) {
            yield return null;
            var share = ChangedShare(closed, open, DoorRect(s, ring));
            s.Metric(name + ": share of the door's pixels that differ between the closed and the open picture", share);
            s.Check(share >= MinChangedShare, name + ": the open picture should differ from the closed one over the door's cells; only " + share.ToString("P1") + " of the pixels changed");
        }

        [Scenario("screenshot-each-door-family-closed-and-open", MapSize = 50, Windowed = true, MaxSeconds = 280)]
        static IEnumerator EveryFamily(ScenarioContext s) {
            var edgeScroll = Prefs.EdgeScreenScroll;
            Prefs.EdgeScreenScroll = false;
            try {
                foreach (var (name, def, remote) in Families) {
                    if (remote) yield return RemoteFamily(s, name, def);
                    else yield return PlainFamily(s, name, def);
                }
            }
            finally {
                Prefs.EdgeScreenScroll = edgeScroll;
            }
            s.RequireNoLogErrors();
        }

        static IEnumerator PlainFamily(ScenarioContext s, string name, string def) {
            var fact = DoorFacts.All.First(d => d.Def == def);
            var facing = Rot4.North;
            using (var ring = DoorRing.Build(s, def, facing, DoorFacts.PlacedRotation(fact, facing), fact.Stuff)) {
                ring.Close();
                s.Check(!ring.Door.Open, name + ": the door should be closed at rest");
                yield return PlaceCamera(s, ring.Door.Position, name);
                var closed = s.Screenshot(name + "-closed");
                yield return closed;
                HoldOpen(s, ring);
                s.Check(ring.Door.Open, name + ": the door should be open after its \"Hold open\" command");
                var open = s.Screenshot(name + "-open");
                yield return open;
                yield return Compare(s, ring, name, closed, open);
            }
        }

        static IEnumerator RemoteFamily(ScenarioContext s, string name, string def) {
            var fact = DoorFacts.RemoteOf(def);
            using (var rig = RemoteRig.Build(s, fact, Rot4.North)) {
                rig.Link(rig.Lever);
                s.Tick(RemoteRig.HeldTicks);
                s.Check(!rig.Door.Open, name + ": the door should be closed at rest");
                yield return PlaceCamera(s, rig.Door.Position + IntVec3.North, name);
                var closed = s.Screenshot(name + "-closed");
                yield return closed;
                if (!rig.PressByCommand(rig.Lever, out var failure)) s.Fail(name + ": opening by the lever: " + failure);
                s.Tick(300);
                s.Check(rig.Door.Open && rig.ShowsOn(rig.Lever), name + ": the door should be open and the lever on after the lever is used");
                var open = s.Screenshot(name + "-open");
                yield return open;
                yield return Compare(s, rig.Ring, name, closed, open);
            }
        }
    }
}
