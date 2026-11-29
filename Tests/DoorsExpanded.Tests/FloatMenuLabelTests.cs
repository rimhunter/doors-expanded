using System.Text.RegularExpressions;
using Xunit;

namespace DoorsExpanded.Tests;

public class FloatMenuLabelTests
{
    const string Gerund = "using";
    const string ThingLabel = "door lever";
    const string Replacement = "Use door lever";

    static string Format(string pattern, string gerund, string label) {
        var withoutReplace = Regex.Replace(pattern, "\\{replace: (\\{lookup: \\{1\\}; Case; 3\\}); \"[^\"]*\"-\"\"\\}", "$1");
        return withoutReplace.Replace("{lookup: {1}; Case; 3}", label).Replace("{0}", gerund).Replace("{1}", label);
    }

    static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

    static string OldApproach(string label, string thingLabel, string replacement) {
        var index = label.IndexOf(thingLabel, StringComparison.Ordinal);
        return index < 0 ? null : replacement + label.Substring(index + thingLabel.Length);
    }

    public static TheoryData<string, string> Patterns => new() {
        { "English", "Prioritize {0} {1}" },
        { "Turkish", "{0} öncelik ver" },
        { "Japanese", "いますぐ{1}{0}" },
        { "Korean", "우선 {1}{0}" },
        { "Russian", "{0} {replace: {lookup: {1}; Case; 3}; \"область\"-\"\"}" },
        { "Finnish", "Priorisoi kohteen {1} {0}" },
        { "Hungarian", "Vedd előre: {1} {0}" },
    };

    [Theory]
    [MemberData(nameof(Patterns))]
    public void The_whole_text_of_the_game_is_replaced_in_every_language(string language, string pattern) {
        var gamePrefix = Capitalized(Format(pattern, Gerund, ThingLabel));
        Assert.True(FloatMenuLabel.TryReplacePrefix(gamePrefix, gamePrefix, Replacement, out var label), language);
        Assert.Equal(Replacement, label);
    }

    [Theory]
    [MemberData(nameof(Patterns))]
    public void What_the_game_appends_after_its_text_is_kept(string language, string pattern) {
        var gamePrefix = Capitalized(Format(pattern, Gerund, ThingLabel));
        var shown = gamePrefix + ": Reserved by Alice";
        Assert.True(FloatMenuLabel.TryReplacePrefix(shown, gamePrefix, Replacement, out var label), language);
        Assert.Equal(Replacement + ": Reserved by Alice", label);
    }

    [Theory]
    [InlineData("Turkish")]
    [InlineData("Japanese")]
    [InlineData("Korean")]
    [InlineData("Finnish")]
    [InlineData("Hungarian")]
    public void Finding_the_thing_label_inside_the_text_gets_these_languages_wrong(string language) {
        var pattern = language switch {
            "Turkish" => "{0} öncelik ver",
            "Japanese" => "いますぐ{1}{0}",
            "Korean" => "우선 {1}{0}",
            "Finnish" => "Priorisoi kohteen {1} {0}",
            _ => "Vedd előre: {1} {0}",
        };
        var gamePrefix = Capitalized(Format(pattern, Gerund, ThingLabel));
        Assert.NotEqual(Replacement, OldApproach(gamePrefix, ThingLabel, Replacement));
    }

    [Fact]
    public void Finding_the_thing_label_inside_the_text_worked_only_for_English() {
        var gamePrefix = Capitalized(Format("Prioritize {0} {1}", Gerund, ThingLabel));
        Assert.Equal(Replacement, OldApproach(gamePrefix, ThingLabel, Replacement));
    }

    [Fact]
    public void A_label_that_does_not_start_with_the_game_text_is_refused() {
        Assert.False(FloatMenuLabel.TryReplacePrefix("Something else", "Prioritize using door lever", Replacement, out var label));
        Assert.Null(label);
    }

    [Fact]
    public void An_empty_game_text_is_refused() {
        Assert.False(FloatMenuLabel.TryReplacePrefix("Anything", "", Replacement, out _));
    }
}
