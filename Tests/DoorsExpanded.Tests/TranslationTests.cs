using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace DoorsExpanded.Tests;

public class TranslationTests
{
    static readonly string Root = ModRoot.Path;

    static IEnumerable<string> SourceFiles() =>
        Directory.GetFiles(Path.Combine(Root, "Source"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "obj" or "bin" or "Lib"));

    static Dictionary<string, string> EnglishKeyed() =>
        Directory.GetFiles(Path.Combine(Root, "Languages", "English", "Keyed"), "*.xml")
            .SelectMany(f => XDocument.Load(f).Root.Elements())
            .ToDictionary(e => e.Name.LocalName, e => e.Value);

    static readonly string[] GameKeys = { "CommandToggleDoorHoldOpen", "PrioritizeGeneric" };

    [Fact]
    public void Source_has_files_to_check() {
        Assert.True(SourceFiles().Count() >= 20, "the check found too few source files, so it would pass on nothing");
    }

    [Fact]
    public void No_code_file_passes_a_literal_with_letters_to_a_drawing_or_message_call() {
        var bad = SourceFiles().Where(f => Path.GetFileName(f) != "TLog.cs").SelectMany(f => DrawnTextCheck.Find(File.ReadAllText(f)).Select(m => Path.GetRelativePath(Root, f) + " " + m)).ToList();
        Assert.True(bad.Count == 0, "English text written in code instead of a translation key: " + string.Join(" | ", bad));
    }

    [Theory]
    [InlineData("Messages.Message(\"Planted message\", MessageTypeDefOf.NeutralEvent);")]
    [InlineData("var l = LetterMaker.MakeLetter(\"Planted label\", \"Planted text\", LetterDefOf.NeutralEvent);")]
    [InlineData("Find.LetterStack.ReceiveLetter(\"Planted\", \"text\", LetterDefOf.NeutralEvent);")]
    [InlineData("SendStandardLetter(\"Planted label\", \"Planted text\", LetterDefOf.ThreatSmall, parms, pawns);")]
    [InlineData("var m = new TransitionAction_Message(\"Planted message\", MessageTypeDefOf.ThreatSmall);")]
    [InlineData("var m = new TransitionAction_Message($\"Planted {x}\", MessageTypeDefOf.ThreatSmall);")]
    [InlineData("var c = new Command_Action { defaultLabel = \"Planted gizmo\" };")]
    [InlineData("var o = new FloatMenuOption(\"Planted option\", null);")]
    [InlineData("TooltipHandler.TipRegion(rect, \"Planted tip\");")]
    [InlineData("ls.Label(\"Planted label\");")]
    [InlineData("ls.Label(\"Hello world\".Translate());")]
    [InlineData("ls.Label(\"Hello world\".TryTranslate(out var t));")]
    [InlineData("ls.Label(\"中文标签\");")]
    [InlineData("ls.Label(string.Format(\"Planted {0}\", x));")]
    [InlineData("ls.Label(\"Planted \" + x);")]
    [InlineData("ls.Label(x + \" planted\");")]
    [InlineData("const string Planted = \"Planted label\"; ls.Label(Planted);")]
    [InlineData("var p = @\"\\\"; ls.Label(\"Planted\");")]
    [InlineData("var p = \"\"\"a \" b\"\"\"; ls.Label(\"Planted\");")]
    [InlineData("var q = @\"say \"\"//\"\" ok\"; ls.Label(\"Planted\");")]
    [InlineData("var q = @\"a\\\"; var r = @\"b\\\"; ls.Label(@\"Planted\\\");")]
    [InlineData("ls.Label(@\"Planted\");")]
    [InlineData("ls.Label(@\"Planted \"\"quoted\"\" and a backslash \\\");")]
    [InlineData("ls.Label($@\"Planted {x}\");")]
    [InlineData("ls.Label(@$\"Planted {x}\");")]
    [InlineData("ls.Label(\"\"\"Planted\"\"\");")]
    [InlineData("ls.Label(\"\"\"\n    Planted \"quoted\"\n    \"\"\");")]
    [InlineData("ls.Label($\"\"\"Planted {x}\"\"\");")]
    [InlineData("var u = @\"//\"; ls.Label(\"Planted after a verbatim slash pair\");")]
    [InlineData("Messages.Message(\"Planted\".Named(x), MessageTypeDefOf.NeutralEvent);")]
    [InlineData("Messages.Message(\"Planted\" + x, MessageTypeDefOf.NeutralEvent); Log.Warning(\"a log line\");")]
    [InlineData("ls.Label(\"Planted\" + Log.Format(x));")]
    [InlineData("var label = $\"{a} ({w}x{h})\";")]
    [InlineData("def.label = $\"{x}x{y}\";")]
    [InlineData("Messages.Message(string.Format(\"Planted {0}\", Log.Format(x)), MessageTypeDefOf.NeutralEvent);")]
    [InlineData("yield return new Command_Action { defaultLabel = \"Planted gizmo\" };")]
    [InlineData("ls.Label(x.Named(\"LEADER\") + \"Planted\");")]
    [InlineData("MapGenerator.SetVar(\"Planted\", x);")]
    [InlineData("var d = new Dialog { tutorTag = \"Planted\" };")]
    [InlineData("Draw(\"Planted label\");")]
    [InlineData("var u = \"//\"; ls.Label(\"Planted after a slash pair\");")]
    [InlineData("ls.Label(\"Planted\"); /* \" */ ls.Label(\"Planted two\");")]
    public void A_planted_literal_is_rejected(string code) {
        Assert.NotEmpty(DrawnTextCheck.Find("class P {\nvoid M() {\n" + code + "\n}\n}"));
    }

    [Theory]
    [InlineData("var a = \"SrKey\".Translate();")]
    [InlineData("Messages.Message(\"SrKey\".Translate(x, y), MessageTypeDefOf.ThreatSmall);")]
    [InlineData("var l = \"SrKey\"\n    .Translate((NamedArgument) x).CapitalizeFirst();")]
    [InlineData("Log.Warning(\"a log line\");")]
    [InlineData("Log.Error($\"{DoorTag}target must be a map.\");")]
    [InlineData("throw new InvalidOperationException(\"an error message\");")]
    [InlineData("Scribe_Values.Look(ref _point, \"_point\");")]
    [InlineData("Log.Warning(@\"a log line\");")]
    [InlineData("Log.Error($@\"{DoorTag}a log line\");")]
    [InlineData("throw new InvalidOperationException(@\"an error message\");")]
    [InlineData("ls.Label($\"{\"SrKey\".Translate()}: {x}\");")]
    [InlineData("var s = x.ToString(\"F1\");")]
    [InlineData("// ls.Label(\"a comment\");")]
    [InlineData("/* ls.Label(\"a comment\"); */")]
    [InlineData("ls.Label(string.Format(\"SrKey\".Translate(), x));")]
    [InlineData("ls.Label(x.Named(\"LEADER\"));")]
    [InlineData("TLog.Log(this, $\"{x}: removing {y}\");")]
    [InlineData("TLog.Log(typeof(P), string.Format(\"{0}.label: {1}\", a, b));")]
    [InlineData("var h = new Harmony(\"a.b.c\");")]
    [InlineData("[Obsolete(\"Use the other one\")]\nvoid M() {}")]
    [InlineData("yield return $\"{this} must have a category\";")]
    [InlineData("var f = AccessTools.FieldRefAccess<A, B>(\"drawBatch\");")]
    [InlineData("if (def.defName.Contains(\"Wall\")) return;")]
    [InlineData("var t = ContentFinder<Texture2D>.Get(\"UI/Buttons/Thing\", true);")]
    public void Keys_logs_errors_and_comments_are_accepted(string code) {
        Assert.Empty(DrawnTextCheck.Find("class P {\nvoid M() {\n" + code + "\n}\n}"));
    }

    [Fact]
    public void A_planted_literal_is_reported_with_its_line() {
        var found = DrawnTextCheck.Find("class P {\nvoid M() {\nls.Label(\"Planted\");\n}\n}");
        Assert.Equal(new[] { "line 3: \"Planted\"" }, found);
    }

    [Fact]
    public void Every_key_the_code_translates_has_an_English_text() {
        var english = EnglishKeyed();
        var used = SourceFiles().SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"([A-Za-z0-9_.]+)\"\\s*\\.(?:Translate|TryTranslate)\\b").Select(m => m.Groups[1].Value)).ToHashSet();
        Assert.True(used.Count >= 15, "the check found too few translated keys: " + used.Count);
        var missing = used.Except(GameKeys).Except(english.Keys).OrderBy(k => k).ToList();
        Assert.True(missing.Count == 0, "keys used in code with no English text: " + string.Join(", ", missing));
        Assert.True(english.All(p => p.Value.Trim().Length > 0), "an English key has no text");
    }
}
