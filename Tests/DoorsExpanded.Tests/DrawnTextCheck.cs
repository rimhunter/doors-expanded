using System.Text.RegularExpressions;

namespace DoorsExpanded.Tests;

static class DrawnTextCheck
{
    const string Hole = @"\{[^{}]*\}";
    static readonly Regex Literal = new(
        @"\$?""""""[\s\S]*?""""""" +
        @"|(?:\$@|@\$?)""(?:[^""]|"""")*""" +
        @"|\$""(?:[^""\\{]|\\.|\{\{|" + Hole + @")*""" +
        @"|""(?:[^""\\]|\\.)*""");
    static readonly Regex Comment = new(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline);
    static readonly Regex Tokens = new(Comment + "|" + @"'(?:[^'\\]|\\.)'|" + Literal, RegexOptions.Singleline);
    static readonly Regex NotDrawnCallee = new(
        @"(?:\bT?Log\.\w+|\bnew\s+\w*Exception|\bScribe_\w+\.Look|\bAccessTools\.\w+(?:<[^>]*>)?|\bContentFinder<[^>]*>\.Get" +
        @"|\bMaterialPool\.MatFrom|\bnew\s+Harmony|\bPatchTarget|\bObsolete|\.Named|\.Contains)\s*$");
    static readonly Regex NotDrawnStatement = new(@"\byield\s+return\s*$|\bstring\s+QuoteString\([^)]*\)\s*=>[^;]*$");
    static readonly Regex TwoLetters = new(@"\p{L}{2}");
    static readonly Regex OneLetter = new(@"\p{L}");
    static readonly Regex KeyShape = new(@"^""[A-Za-z0-9_.]+""$");
    static readonly Regex Interpolation = new(Hole);
    static readonly Regex Escape = new(@"\\.");
    static readonly Regex Translated = new(@"^\s*\.(?:Translate|TryTranslate)\b");

    public static List<string> Find(string source) {
        var text = Tokens.Replace(source, m => m.Value.StartsWith("//") || m.Value.StartsWith("/*") ? Regex.Replace(m.Value, @"[^\n]", " ") : m.Value);
        var masked = Literal.Replace(text, m => new string('S', m.Length));
        var found = new List<string>();
        foreach (Match m in Literal.Matches(text)) {
            var literal = m.Value;
            var shown = literal.Contains('$') ? Interpolation.Replace(literal, "") : literal;
            if (!(literal.Contains('$') ? OneLetter : TwoLetters).IsMatch(Escape.Replace(shown, ""))) continue;
            if (KeyShape.IsMatch(literal) && Translated.IsMatch(text.Substring(m.Index + m.Length))) continue;
            var start = new[] { ';', '{', '}' }.Max(c => masked.LastIndexOf(c, m.Index));
            var before = masked.Substring(start + 1, m.Index - start - 1);
            if (NotDrawnStatement.IsMatch(before) || EnclosingCalls(before).Any(call => NotDrawnCallee.IsMatch(call))) continue;
            found.Add("line " + (text.Take(m.Index).Count(c => c == '\n') + 1) + ": " + literal);
        }
        return found;
    }

    static IEnumerable<string> EnclosingCalls(string before) {
        var depth = 0;
        for (var i = before.Length - 1; i >= 0; i--) {
            if (before[i] == ')' || before[i] == ']') depth++;
            else if ((before[i] == '(' || before[i] == '[') && depth-- == 0) { depth = 0; yield return before.Substring(0, i); }
        }
    }
}
