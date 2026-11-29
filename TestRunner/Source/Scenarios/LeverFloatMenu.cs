using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class LeverFloatMenu
    {
        public const string Name = "remote-the-float-menu-on-a-linked-lever-reads-use-door-lever-in-the-game-language";

        // The mod's own shipped text, recorded: the lever's label (Defs PH_DoorLever label, Japanese DefInjected PH_DoorLever.label)
        // in its PH_UseButtonOrLever key ("Use {0}", "{0}を使用"). Japanese puts the label first, as does the game's own Japanese
        // PrioritizeGeneric ("いますぐ{1}{0}"). The scenario also reads the shipped files at run time and requires the same text.
        static readonly Dictionary<string, string> Expected = new Dictionary<string, string> {
            ["English"] = "Use door lever",
            ["Japanese"] = "ドアレバーを使用",
        };

        static string ShippedLabel(string folder) {
            var root = ScenarioContext.Def("PH_DoorLever").modContentPack.RootDir;
            var languages = Path.Combine(root, "Languages", folder);
            var pattern = Directory.GetFiles(Path.Combine(languages, "Keyed"), "*.xml")
                .SelectMany(f => XDocument.Load(f).Root.Elements("PH_UseButtonOrLever")).Single().Value;
            var label = folder == "English"
                ? Directory.GetFiles(Path.Combine(root, "Defs"), "*.xml", SearchOption.AllDirectories)
                    .SelectMany(f => XDocument.Load(f).Root.Elements("ThingDef"))
                    .Single(d => (string)d.Element("defName") == "PH_DoorLever").Element("label").Value
                : Directory.GetFiles(Path.Combine(languages, "DefInjected", "ThingDef"), "*.xml")
                    .SelectMany(f => XDocument.Load(f).Root.Elements("PH_DoorLever.label")).Single().Value;
            return pattern.Replace("{0}", label).CapitalizeFirst();
        }

        [Scenario(Name, MapSize = 50, MaxSeconds = 90)]
        static void Label(ScenarioContext s) {
            var language = LanguageDatabase.activeLanguage.folderName;
            var folder = LanguageDatabase.activeLanguage.LegacyFolderName;
            if (!Expected.TryGetValue(folder, out var expected))
                throw new ScenarioFailure("no expected label is recorded for the language " + language + "; run in English or with --language \"Japanese (日本語)\"");
            s.AreEqual(expected, ShippedLabel(folder), "the recorded label compared with the mod's shipped " + folder + " files");
            using (var rig = RemoteRig.Build(s, DoorFacts.RemoteOf("PH_DoorRemoteDouble"), Rot4.North)) {
                rig.Link(rig.Lever);
                var labels = rig.FloatMenuOn(rig.Lever).Select(o => o.Label).ToList();
                s.Check(labels.Contains(expected), "in " + language + " the colonist's float menu on the linked lever should offer \"" + expected + "\"; it offers: " + string.Join(" | ", labels));
                s.Check(!rig.Door.Open, "the door should be closed before the option is picked");
                if (rig.PressByFloatMenu(rig.Lever, expected, out var failure)) {
                    s.Check(rig.Door.Open, "in " + language + " picking \"" + expected + "\" should have the colonist open the linked door");
                    s.Tick(RemoteRig.HeldTicks);
                    s.Check(rig.Door.Open, "in " + language + " the linked door should stay open after \"" + expected + "\" until the lever is used again");
                    s.Check(rig.PressByFloatMenu(rig.Lever, expected, out failure), "in " + language + " picking \"" + expected + "\" again: " + failure);
                    s.RunUntil(() => !rig.Door.Open, RemoteRig.CloseMaxTicks);
                    s.Check(!rig.Door.Open, "in " + language + " picking \"" + expected + "\" again should have the colonist close the linked door");
                }
                else s.Fail(failure);
            }
            s.RequireNoLogErrors();
        }
    }
}
