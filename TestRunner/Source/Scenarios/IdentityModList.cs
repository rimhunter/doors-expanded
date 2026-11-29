using System;
using System.Collections;
using System.Linq;
using RimWorld;
using Verse;

namespace RimhunterTestRunner.Scenarios
{
    static class IdentityModList
    {
        const string OurPackageId = "rimhunter.doorsexpanded";
        const string Original = "jecrell.doorsexpanded";
        const string Deco = "CheaterEater.DECO";

        static ModMetaData Mod(string packageId) {
            var mod = ModLister.GetModWithIdentifier(packageId, ignorePostfix: true);
            if (mod == null) throw new ScenarioFailure("the stand-in mod " + packageId + " is not in the Mods folder");
            return mod;
        }

        static string WarningOf(ModMetaData ours) {
            ModsConfig.GetModWarnings().TryGetValue(ours.PackageId, out var warning);
            return warning;
        }

        [Scenario("screenshot-mod-list-warns-when-the-original-doors-expanded-or-deco-is-also-enabled", MapSize = 40, Windowed = true, MaxSeconds = 150,
            StageMods = "TestRunner/Fixtures/original-doors-expanded TestRunner/Fixtures/deco-doors-expanded")]
        static IEnumerator ModListWarning(ScenarioContext s) {
            var page = new Page_ModsConfig();
            Find.WindowStack.Add(page);
            yield return null;
            var ours = Mod(OurPackageId);
            var original = Mod(Original);
            var deco = Mod(Deco);
            s.Check(!original.Active, "the original Doors Expanded should start inactive");
            s.Check(!deco.Active, "DECO should start inactive");
            s.Check(string.IsNullOrEmpty(WarningOf(ours)), "the mod list should not warn about this mod when nothing else is enabled, was: " + WarningOf(ours));
            try {
                ModsConfig.SetActive(deco, true);
                var decoWarning = WarningOf(ours);
                if (decoWarning == null) s.Fail("the game gave no mod warning for " + ours.PackageId + " with DECO enabled");
                else s.Check(decoWarning.IndexOf(deco.Name, StringComparison.OrdinalIgnoreCase) >= 0, "the game's warning for this mod should name DECO, was: " + decoWarning);
                ModsConfig.SetActive(deco, false);
                s.Check(string.IsNullOrEmpty(WarningOf(ours)), "the warning should go once DECO is turned off, was: " + WarningOf(ours));

                ModsConfig.SetActive(original, true);
                page.SelectMod(ours);
                var shot = s.Screenshot("01-mod-list-incompatibility-warning");
                yield return shot;
                var warning = WarningOf(ours);
                if (warning == null) s.Fail("the game gave no mod warning for " + ours.PackageId + " with the original Doors Expanded enabled");
                else s.Check(warning.IndexOf(original.Name, StringComparison.OrdinalIgnoreCase) >= 0, "the game's warning for this mod should name the original Doors Expanded, was: " + warning);
                var incompatible = "ModIncompatibleWith".Translate("").Resolve().Trim();
                s.Check(shot.ShowsText(incompatible), "the mod list should show \"" + incompatible + "\" for this mod; it showed: " + shot.TextsMatching("incompatible"));
                s.Check(shot.Texts.Count(t => t.Text == original.Name) >= 2, "the mod list should show the original Doors Expanded among the enabled mods and in the incompatibility row; it showed: " + shot.TextsMatching(original.Name));
            }
            finally {
                ModsConfig.SetActive(original, false);
                ModsConfig.SetActive(deco, false);
                page.Close(doCloseSound: false);
            }
            yield return null;
            s.Check(!page.IsOpen, "the mod list should close without saving once the stand-ins are turned off again");
        }
    }
}
