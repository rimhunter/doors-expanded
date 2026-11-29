using System.Diagnostics;
using System.Xml.Linq;
using Xunit;

namespace DoorsExpanded.Tests;

public class ModFolderTests
{
    static readonly string Root = ModRoot.Path;

    static XElement Load(string relative) => XDocument.Load(Path.Combine(Root, relative)).Root;

    static string Git(string arguments) {
        var git = Process.Start(new ProcessStartInfo("git", arguments) {
            WorkingDirectory = Root, RedirectStandardOutput = true, RedirectStandardError = true,
        });
        var output = git.StandardOutput.ReadToEnd();
        var error = git.StandardError.ReadToEnd();
        git.WaitForExit();
        Assert.True(git.ExitCode == 0, "git " + arguments + " failed: " + error);
        return output.Trim();
    }

    static IEnumerable<string> RepoFiles() =>
        Git("ls-files --cached --others --exclude-standard")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.StartsWith("TestRunner/shared"))
            .Select(p => Path.Combine(Root, p))
            .Where(File.Exists);

    [Fact]
    public void About_supports_exactly_1_6_and_1_7() {
        var about = Load("About/About.xml");
        Assert.Equal(new[] { "1.6", "1.7" }, about.Element("supportedVersions").Elements("li").Select(l => l.Value));
    }

    [Fact]
    public void About_declares_Harmony_as_its_one_dependency() {
        var ids = Load("About/About.xml").Element("modDependencies").Elements("li").Select(l => l.Element("packageId").Value);
        Assert.Equal(new[] { "brrainz.harmony" }, ids);
    }

    [Fact]
    public void Load_folders_pick_the_matching_build_for_each_game_version() {
        var folders = Load("LoadFolders.xml");
        Assert.Equal(new[] { "/", "1.6" }, folders.Element("v1.6").Elements("li").Select(l => l.Value));
        Assert.Equal(new[] { "/", "1.7" }, folders.Element("v1.7").Elements("li").Select(l => l.Value));
        Assert.Equal(new[] { "v1.6", "v1.7" }, folders.Elements().Select(e => e.Name.LocalName));
    }

    [Fact]
    public void No_prebuilt_binary_is_committed() {
        Assert.Equal("", Git("ls-files -- \"*.dll\" \"*.pdb\" \"*.exe\""));
    }

    [Fact]
    public void The_old_per_version_folders_are_gone() {
        Assert.Equal("", Git("ls-files -- 1.0 1.1 1.2 1.3 1.4 1.5 \"1.1+1.2\""));
    }

    [Fact]
    public void The_mod_project_references_only_the_game_and_Harmony() {
        var csproj = Load("Source/ProjectHeron.csproj");
        Assert.Empty(csproj.Descendants("Reference"));
        var references = csproj.Descendants("PackageReference").Select(r => r.Attribute("Include").Value).OrderBy(v => v);
        Assert.Equal(new[] { "Krafs.Rimworld.Ref", "Lib.Harmony" }, references);
    }

    [Fact]
    public void The_game_assembly_keeps_the_original_name_other_mods_reference() {
        Assert.Equal("DoorsExpanded", Load("Source/ProjectHeron.csproj").Descendants("AssemblyName").Single().Value);
    }

    [Fact]
    public void No_file_carries_the_games_own_Building_Door_header() {
        Assert.Empty(GameCode.FilesCarryingHeader(RepoFiles()));
    }

    [Fact]
    public void The_header_check_finds_a_file_that_carries_it() {
        var dir = Directory.CreateTempSubdirectory();
        try {
            var dirty = Path.Combine(dir.FullName, "Building_Door.cs");
            var clean = Path.Combine(dir.FullName, "Clean.cs");
            File.WriteAllText(dirty, "// This is " + GameCode.HeaderSentence + ".\nclass Building_Door {}\n");
            File.WriteAllText(clean, "class Clean {}\n");
            Assert.Equal(new[] { dirty }, GameCode.FilesCarryingHeader(new[] { dirty, clean }));
        }
        finally {
            dir.Delete(true);
        }
    }

    [Fact]
    public void The_game_code_reference_folder_is_not_in_the_tree() {
        Assert.Equal("", Git("ls-files -- Source/Building_Door_Reference"));
        Assert.False(Directory.Exists(Path.Combine(Root, "Source", "Building_Door_Reference")));
    }
}
