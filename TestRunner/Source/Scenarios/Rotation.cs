using System.Reflection;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class Rotation
    {
        static string Cycle(string defName, RotationDirection direction) {
            var designator = new Designator_Build(ScenarioContext.Def(defName));
            var field = typeof(Designator_Place).GetField("placingRot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var handle = typeof(Designator_Place).GetMethod("HandleRotation", BindingFlags.Instance | BindingFlags.NonPublic);
            var seen = new System.Collections.Generic.List<string> { ((Rot4)field.GetValue(designator)).ToStringHuman() };
            for (var i = 0; i < 4; i++) {
                handle.Invoke(designator, new object[] { direction });
                seen.Add(((Rot4)field.GetValue(designator)).ToStringHuman());
            }
            return string.Join(" ", seen);
        }

        [Scenario("placement-rotating-a-door-that-cannot-face-south-skips-south", MapSize = 30)]
        static void SkipsSouth(ScenarioContext s) {
            s.AreEqual("North East West North East", Cycle("PH_DoorBlastDoor", RotationDirection.Clockwise), "clockwise rotation of the blast door that cannot face south");
            s.AreEqual("North West East North West", Cycle("PH_DoorBlastDoor", RotationDirection.Counterclockwise), "counterclockwise rotation of the blast door that cannot face south");
            s.AreEqual("North East South West North", Cycle("PH_DoorDouble", RotationDirection.Clockwise), "clockwise rotation of the double door, which can face south");
            s.AreEqual("North East South West North", Cycle("Door", RotationDirection.Clockwise), "clockwise rotation of the vanilla door");
            s.RequireNoLogErrors();
        }
    }
}
