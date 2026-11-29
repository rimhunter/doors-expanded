using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class Translations
    {
        public const string Name = "translation-booted-language-door-label-and-gizmo-text-come-from-the-language-files";

        const string RunnerPackageId = "rimhunter.doorsexpanded.testrunner";

        sealed class Texts
        {
            public string JailDoorLabel, LeverLabel, WorkGiverLabel, WorkGiverGerund, JobReport, ConnectText, UseText;
        }

        static string RecordedFile() {
            var runner = LoadedModManager.RunningModsListForReading.FirstOrDefault(m => m.PackageId == RunnerPackageId);
            if (runner == null) throw new ScenarioFailure("the runner mod " + RunnerPackageId + " is not running");
            return Path.Combine(runner.RootDir, "Fixtures", "original-translations.xml");
        }

        static string Text(XElement language, string name) => (string)language.Element(name);

        const string AskedLanguageVariable = "RIMHUNTER_EXPECT_LANGUAGE";

        static void RequireAskedLanguage(string active) {
            var asked = Environment.GetEnvironmentVariable(AskedLanguageVariable);
            if (string.IsNullOrEmpty(asked))
                throw new ScenarioFailure(AskedLanguageVariable + " is not set; the launch must pass --game-env " + AskedLanguageVariable + "=<the --language folder, or English>");
            if (asked != active)
                throw new ScenarioFailure("the launch asked for the language '" + asked + "' but the game started in '" + active + "'");
        }

        static Texts ExpectedFor(XElement recorded, string folder) {
            var english = recorded.Elements("Language").Single(l => (string)l.Attribute("name") == "English");
            var own = recorded.Elements("Language").SingleOrDefault(l => (string)l.Attribute("name") == folder);
            if (own == null) throw new ScenarioFailure("the recorded original texts hold no language " + folder);
            return new Texts {
                JailDoorLabel = Text(own, "JailDoorLabel") ?? Text(english, "JailDoorLabel"),
                LeverLabel = Text(own, "LeverLabel") ?? Text(english, "LeverLabel"),
                WorkGiverLabel = Text(own, "WorkGiverLabel") ?? Text(english, "WorkGiverLabel"),
                WorkGiverGerund = Text(own, "WorkGiverGerund") ?? Text(english, "WorkGiverGerund"),
                JobReport = Text(own, "JobReport") ?? Text(english, "JobReport"),
                ConnectText = Text(own, "ConnectText") ?? Text(english, "ConnectText"),
                UseText = Text(own, "UseText") ?? Text(english, "UseText"),
            };
        }

        static string[] GizmoLabels(Thing thing) => thing.GetGizmos().OfType<Command>().Select(g => g.defaultLabel).ToArray();

        static bool LooksLikeMissingKey(string drawn) =>
            Regex.IsMatch(drawn, @"\b(PH_|DoorsExpanded)[A-Za-z_]+\b|Translation missing|\bTODO\b|NoTranslation|⸨|⸩");

        [Scenario(Name, MapSize = 50, MaxSeconds = 120, SelfTest = true)]
        static void BootedLanguage(ScenarioContext s) {
            var language = LanguageDatabase.activeLanguage.folderName;
            var folder = LanguageDatabase.activeLanguage.LegacyFolderName;
            RequireAskedLanguage(language);
            var recorded = XDocument.Load(RecordedFile()).Root;
            var expected = ExpectedFor(recorded, folder);
            var sizeFormat = (string)recorded.Element("SizeLabelFormat");

            var jail = ScenarioContext.Def("PH_DoorJail").label;
            s.AreEqual(expected.JailDoorLabel, jail, language + ": the label of the jail door the game shows");
            s.Check(!LooksLikeMissingKey(jail), language + ": the jail door label shows a missing-key marker: " + jail);

            var door = ScenarioContext.Def("Door").label;
            var oneByOne = sizeFormat.Replace("{0}", "\u0001").Replace("{1}", "1").Replace("{2}", "1").Split('\u0001');
            s.Check(door.StartsWith(oneByOne[0]) && door.EndsWith(oneByOne[1]) && door.Length > oneByOne[0].Length + oneByOne[1].Length,
                language + ": the game's door label '" + door + "' should be its own label followed by the size, written as '" + sizeFormat + "'");
            var baseLabel = door.Substring(oneByOne[0].Length, door.Length - oneByOne[0].Length - oneByOne[1].Length);
            foreach (var (def, x, z) in new[] { ("PH_DoorDouble", 2, 1), ("PH_DoorTriple", 3, 1) }) {
                var wanted = sizeFormat.Replace("{0}", baseLabel).Replace("{1}", x.ToString()).Replace("{2}", z.ToString());
                s.AreEqual(wanted, ScenarioContext.Def(def).label, language + ": the label of " + def + " the game shows (the door's label and its size)");
            }

            s.AreEqual(expected.WorkGiverLabel, DefDatabase<WorkGiverDef>.GetNamed("PH_UseRemoteButton").label, language + ": the label of the work giver the game shows (the def's own text, no translation injects it)");
            s.AreEqual(expected.WorkGiverGerund, DefDatabase<WorkGiverDef>.GetNamed("PH_UseRemoteButton").gerund, language + ": the gerund of the work giver the game shows");
            s.AreEqual(expected.JobReport, DefDatabase<JobDef>.GetNamed("PH_UseRemoteButton").reportString, language + ": the report string of the job the game shows");

            using (var rig = RemoteRig.Build(s, DoorFacts.RemoteOf("PH_DoorRemoteDouble"), Rot4.North)) {
                var doorGizmos = GizmoLabels(rig.Door);
                s.Check(doorGizmos.Contains(expected.ConnectText), language + ": the remote door's gizmos should hold '" + expected.ConnectText + "'; they are: " + string.Join(" | ", doorGizmos));
                s.Check(!doorGizmos.Any(LooksLikeMissingKey), language + ": a remote door gizmo shows a missing-key marker: " + string.Join(" | ", doorGizmos));

                var lever = ScenarioContext.Def(RemoteRig.LeverDef).label;
                s.AreEqual(expected.LeverLabel, lever, language + ": the label of the door lever the game shows");
                var useText = expected.UseText.Replace("{0}", expected.LeverLabel);
                var leverGizmos = GizmoLabels(rig.Lever);
                s.Check(leverGizmos.Contains(useText), language + ": the lever's gizmos should hold '" + useText + "'; they are: " + string.Join(" | ", leverGizmos));
                s.Check(!leverGizmos.Any(LooksLikeMissingKey), language + ": a lever gizmo shows a missing-key marker: " + string.Join(" | ", leverGizmos));
            }
            s.RequireNoLogErrors();
        }
    }
}
