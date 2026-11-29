using System.Linq;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class RemoteRemoval
    {
        const string SaveName = "rimhunter-remote-removal";

        // The door's commands, in order, as translation keys: the game's forbid toggle, power reconnect and hold-open toggle,
        // then the mod's remote commands. The link to a removed lever stays (the original's behavior), so Disconnect is offered.
        static readonly string[] CommandsAfterRemoval = {
            "CommandAllow", "CommandTryReconnectLabel", "CommandToggleDoorHoldOpen",
            "PH_RemoteDoorSecuredRemotely", "PH_ButtonConnect", "PH_ButtonDisconnect",
        };

        static void Press(ScenarioContext s, RemoteRig rig, Building remote, bool byFloatMenu, string what) {
            var pressed = byFloatMenu ? rig.PressByFloatMenu(remote, out var failure) : rig.PressByCommand(remote, out failure);
            if (!pressed) throw new ScenarioFailure(what + ": " + failure);
        }

        [Scenario("remote-removing-a-linked-door-or-remote-leaves-the-rest-working-and-no-error", MapSize = 60, MaxSeconds = 120)]
        static void Removal(ScenarioContext s) {
            using (var a = RemoteRig.Build(s, DoorFacts.RemoteOf("PH_DoorRemoteDouble"), Rot4.North, s.Cell(-12, 0)))
            using (var b = RemoteRig.Build(s, DoorFacts.RemoteOf("PH_DoorBlastDoor"), Rot4.North, s.Cell(12, 0))) {
                a.Link(a.Lever);
                RemoteRig.Link(b.Door, a.Lever);
                Press(s, a, a.Lever, true, "the first use of the lever linked to two doors");
                s.Tick(RemoteRig.HeldTicks);
                s.Check(a.Door.Open && b.Door.Open, "both doors linked to the lever should be held open after its first use: " + a.Door.Open + " " + b.Door.Open);

                b.Door.Destroy(DestroyMode.Deconstruct);
                s.Tick(1);
                s.Check(RemoteRig.UseGizmo(a.Lever) is { Disabled: false }, "the lever's \"Use\" command should stay enabled after one of its two doors is removed");
                Press(s, a, a.Lever, true, "the use of the lever after one of its doors was removed");
                s.RunUntil(() => !a.Door.Open, RemoteRig.CloseMaxTicks);
                s.Check(!a.Door.Open, "the door still linked to the lever should close by it after the other door was removed");

                a.Lever.Destroy(DestroyMode.Deconstruct);
                s.Tick(1);
                // An expansion adds commands of its own to every building (with Royalty loaded: "Build copy" and two without a label), so only
                // these commands are compared, in their order.
                var expected = CommandsAfterRemoval.Select(k => k.Translate().ToString()).ToList();
                s.AreEqual(string.Join(" | ", expected), string.Join(" | ", a.Door.GetGizmos().OfType<Command>().Select(g => g.defaultLabel).Where(expected.Contains)),
                    "the commands the door offers after its lever was removed (the original keeps the link until the save is reloaded, so it still offers Disconnect); all its commands: " + RemoteRig.GizmoLabels(a.Door));
                RemoteRig.Link(a.Door, a.Button);
                Press(s, a, a.Button, false, "the first use of the button the door was relinked to after its lever was removed");
                s.Check(a.Door.Open, "the door should open by the button it was relinked to");

                a.Button.Destroy(DestroyMode.Deconstruct);
                s.Tick(RemoteRig.HeldTicks);
                s.Check(a.Door.Open, "the door should stay held open after the button that opened it was removed");
                var holdLabel = "CommandToggleDoorHoldOpen".Translate().ToString();
                var hold = a.Door.GetGizmos().OfType<Command_Toggle>().FirstOrDefault(g => g.defaultLabel == holdLabel);
                s.Check(hold != null && !hold.Disabled && hold.isActive(), "the door's own \"" + holdLabel + "\" command should be on and enabled once its button is gone; commands: " + RemoteRig.GizmoLabels(a.Door));
                GameDataSaveLoader.SaveGame(SaveName);
            }
            s.RequireNoLogErrors();
            s.RequireNoPlayerLogErrors();
        }
    }
}
