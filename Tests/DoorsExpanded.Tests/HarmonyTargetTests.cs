using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;

namespace DoorsExpanded.Tests;

public class HarmonyTargetTests
{
    const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static readonly string[] ExpectedPatches = {
        "Blueprint.SpawnSetup:Prefix",
        "DesignatorUtility.GUIDoRotationControls:Prefix",
        "Designator_Place.HandleRotation:Postfix",
        "FloatMenuOptionProvider_WorkGivers.GetWorkGiverOption:Postfix",
        "GhostDrawer.DrawGhostThing:Transpiler",
        "GhostUtility.GhostGraphicFor:Transpiler",
        "StatWorker_ContainmentStrength.CalculateDoorStats:Postfix",
        "Thing.DrawAt:Prefix",
    };

    static string Packages => Environment.GetEnvironmentVariable("NUGET_PACKAGES")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

    static MetadataLoadContext Context(string version) {
        var refs = version == "1.6"
            ? Path.Combine(Packages, "krafs.rimworld.ref", "1.6.4871", "ref", "net472")
            : Path.Combine(Packages, "krafs.rimworld.ref", "1.7.5021-unstable", "ref", "net10.0");
        var harmony = Path.Combine(Packages, "lib.harmony", "2.4.3", "lib", version == "1.6" ? "net48" : "net9.0", "0Harmony.dll");
        var mod = Path.Combine(ModRoot.Path, version, "Assemblies", "DoorsExpanded.dll");
        foreach (var path in new[] { refs, harmony, mod })
            Assert.True(File.Exists(path) || Directory.Exists(path), "missing " + path + "; build both game versions first (dotnet build)");
        var paths = new List<string> { mod, harmony };
        paths.AddRange(Directory.GetFiles(refs, "*.dll"));
        if (version == "1.6")
            return new MetadataLoadContext(new PathAssemblyResolver(paths), "mscorlib");
        paths.AddRange(Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"));
        return new MetadataLoadContext(new PathAssemblyResolver(paths), "System.Private.CoreLib");
    }

    static Type Unref(Type type) => type.IsByRef ? type.GetElementType() : type;

    static FieldInfo FindField(Type type, string name) {
        for (var t = type; t != null; t = t.BaseType) {
            var field = t.GetField(name, AllMembers | BindingFlags.DeclaredOnly);
            if (field != null) return field;
        }
        return null;
    }

    static List<(MethodInfo patch, Type type, string method, int kind)> Patches(Assembly mod) {
        var holder = mod.GetType("DoorsExpanded.HarmonyPatches", throwOnError: true);
        var found = new List<(MethodInfo, Type, string, int)>();
        foreach (var method in holder.GetMethods(AllMembers | BindingFlags.DeclaredOnly)) {
            var data = CustomAttributeData.GetCustomAttributes(method).SingleOrDefault(a => a.AttributeType.FullName == "DoorsExpanded.PatchTargetAttribute");
            if (data == null) continue;
            found.Add((method, (Type)data.ConstructorArguments[0].Value, (string)data.ConstructorArguments[1].Value, (int)data.ConstructorArguments[2].Value));
        }
        return found;
    }

    [Theory]
    [InlineData("1.6")]
    [InlineData("1.7")]
    public void Every_patch_target_exists_once_in_the_game_the_load_folder_is_built_for(string version) {
        using var context = Context(version);
        var patches = Patches(context.LoadFromAssemblyPath(Path.Combine(ModRoot.Path, version, "Assemblies", "DoorsExpanded.dll")));
        Assert.Equal(ExpectedPatches, patches.Select(p => p.type.Name + "." + p.method + ":" + (PatchKindName)p.kind).OrderBy(n => n, StringComparer.Ordinal));
        foreach (var patch in patches) {
            var candidates = patch.type.GetMethods(AllMembers | BindingFlags.FlattenHierarchy).Where(m => m.Name == patch.method).ToList();
            Assert.True(candidates.Count == 1, version + ": " + patch.type.FullName + "." + patch.method + " resolves to " + candidates.Count + " methods, Harmony needs exactly 1");
        }
    }

    enum PatchKindName { Prefix, Postfix, Transpiler }

    [Theory]
    [InlineData("1.6")]
    [InlineData("1.7")]
    public void Every_parameter_of_every_patch_binds_the_way_Harmony_binds_it(string version) {
        using var context = Context(version);
        var patches = Patches(context.LoadFromAssemblyPath(Path.Combine(ModRoot.Path, version, "Assemblies", "DoorsExpanded.dll")));
        var problems = new List<string>();
        foreach (var (patch, type, name, kind) in patches) {
            var target = type.GetMethods(AllMembers | BindingFlags.FlattenHierarchy).Single(m => m.Name == name);
            var label = version + " " + patch.Name + " -> " + type.Name + "." + name;
            if (kind == (int)PatchKindName.Transpiler) {
                var parameters = patch.GetParameters();
                if (parameters.Length != 1 || parameters[0].ParameterType.FullName?.StartsWith("System.Collections.Generic.IEnumerable`1[[HarmonyLib.CodeInstruction") != true)
                    problems.Add(label + ": a transpiler takes one IEnumerable<CodeInstruction>");
                continue;
            }
            if (kind == (int)PatchKindName.Postfix && patch.ReturnType.FullName != "System.Void")
                problems.Add(label + ": a postfix here returns void");
            if (kind == (int)PatchKindName.Prefix && patch.ReturnType.FullName is not ("System.Void" or "System.Boolean"))
                problems.Add(label + ": a prefix returns void or bool");
            foreach (var parameter in patch.GetParameters()) {
                var parameterType = Unref(parameter.ParameterType);
                var parameterName = parameter.Name;
                if (parameterName == "__instance") {
                    if (target.IsStatic || !parameterType.IsAssignableFrom(target.DeclaringType))
                        problems.Add(label + ": __instance " + parameterType.Name + " does not fit " + target.DeclaringType.Name);
                }
                else if (parameterName == "__result") {
                    if (Unref(target.ReturnType).FullName != parameterType.FullName)
                        problems.Add(label + ": __result is " + parameterType.Name + " but the target returns " + target.ReturnType.Name);
                }
                else if (parameterName.StartsWith("___")) {
                    var field = FindField(target.DeclaringType, parameterName.Substring(3));
                    if (field == null || field.FieldType.FullName != parameterType.FullName)
                        problems.Add(label + ": no field " + parameterName.Substring(3) + " of type " + parameterType.Name);
                }
                else {
                    var match = target.GetParameters().SingleOrDefault(p => p.Name == parameterName);
                    if (match == null || Unref(match.ParameterType).FullName != parameterType.FullName)
                        problems.Add(label + ": the target has no parameter " + parameterName + " of type " + parameterType.Name);
                }
            }
        }
        Assert.Empty(problems);
    }
}
