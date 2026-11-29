using System.Collections;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class SavedSettings
    {
        const string ModType = "DoorsExpanded.DoorsExpandedMod";

        static Mod DoorsExpanded => LoadedModManager.ModHandles.Single(m => m.GetType().FullName == ModType);

        static string SettingsFile => Path.Combine(GenFilePaths.ConfigFolderPath, GenText.SanitizeFilename("Mod_" + DoorsExpanded.Content.FolderName + "_DoorsExpandedMod.xml"));

        static string LogLevelInFile => XDocument.Load(SettingsFile).Root.Element("ModSettings").Element("logLevel")?.Value;

        static string Dump(System.Collections.Generic.IEnumerable<DrawnText> texts) => string.Join(" | ", texts.Select(t => t.ToString()));

        static string Label(string key) => key.Translate().ToString();

        [Scenario("settings-log-level-chosen-in-the-settings-window-is-written-to-the-file", MapSize = 40, Windowed = true, OnlyOn = "1.7")]
        static IEnumerator ChosenLogLevelIsWritten(ScenarioContext s) {
            s.Check(!File.Exists(SettingsFile), "no settings file before the settings window closes: " + SettingsFile);
            var dialog = new Dialog_ModSettings(DoorsExpanded);
            Find.WindowStack.Add(dialog);
            yield return s.DrawFrame();
            var opened = s.DrawFrame();
            yield return opened;
            var debug = opened.Texts.FirstOrDefault(t => t.Text == Label("DoorsExpanded_logLevel_Debug"));
            s.Check(debug != null, "the settings window should show the Debug log level. Drawn: " + Dump(opened.Texts));
            if (debug == null) yield break;
            s.AreEqual("Debug", Label("DoorsExpanded_logLevel_Debug"), "the name of the Debug log level");
            yield return s.Click(debug);
            for (var i = 0; i < 3; i++) yield return s.DrawFrame();
            var closing = s.DrawFrame();
            yield return closing;
            var close = closing.Texts.FirstOrDefault(t => t.Text == "CloseButton".Translate().ToString());
            s.Check(close != null, "the settings window should have a close button. Drawn: " + Dump(closing.Texts));
            if (close == null) yield break;
            yield return s.Click(close);
            for (var i = 0; i < 3; i++) yield return s.DrawFrame();
            s.Check(!Find.WindowStack.Windows.Contains(dialog), "the close button should close the settings window");
            s.Check(File.Exists(SettingsFile), "closing the settings window should write " + SettingsFile);
            if (!File.Exists(SettingsFile)) yield break;
            s.AreEqual("Debug", LogLevelInFile, "the log level written to the file");
            s.RequireNoLogErrors();
        }

        [Scenario("settings-saved-log-level-applies-after-restart", MapSize = 40, SelfTest = true, OnlyOn = "1.7")]
        static void SavedLogLevelApplies(ScenarioContext s) {
            s.Check(File.Exists(SettingsFile), "the seeded settings file should be in place: " + SettingsFile);
            if (!File.Exists(SettingsFile)) return;
            s.AreEqual("Debug", LogLevelInFile, "setup: the seeded log level");
            var settings = DoorsExpanded.GetType().GetProperty("Settings").GetValue(null);
            var loaded = settings.GetType().GetField("logLevel").GetValue(settings).ToString();
            s.AreEqual("Debug", loaded, "the log level the game loaded from the seeded file");
            s.Check(loaded != "Normal", "setup: the log level differs from the default Normal");
        }
    }
}
