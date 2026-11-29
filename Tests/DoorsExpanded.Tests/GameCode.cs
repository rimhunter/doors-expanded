namespace DoorsExpanded.Tests;

static class GameCode
{
    public const string HeaderSentence = "excluded from the build and " + "is only provided for comparing";

    public static IReadOnlyList<string> FilesCarryingHeader(IEnumerable<string> paths) =>
        paths.Where(p => File.ReadAllText(p).Contains(HeaderSentence)).ToList();
}
