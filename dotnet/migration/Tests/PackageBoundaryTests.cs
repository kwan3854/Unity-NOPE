using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// The package does not depend on CFE: only the importable sample mentions it, and the sample's entry in
    /// package.json and its assembly definition are what the guide and the sample's README say.
    /// </summary>
    public class PackageBoundaryTests
    {
        private const string Cfe = "CSharpFunctionalExtensions";

        private static JsonElement PackageJson()
        {
            using var document = JsonDocument.Parse(Repo.ReadText(Repo.PackagePath + "/package.json"));
            return document.RootElement.Clone();
        }

        [Test]
        public void PackageJson_HasNoDependency()
        {
            var package = PackageJson();
            Assert.That(package.TryGetProperty("dependencies", out var dependencies), Is.True);
            Assert.That(dependencies.ValueKind, Is.EqualTo(JsonValueKind.Object));
            Assert.That(dependencies.EnumerateObject().Select(p => p.Name), Is.Empty);
        }

        [Test]
        public void NoAssemblyDefinitionOfThePackage_OutsideSamples_MentionsCfe()
        {
            var package = Repo.Full(Repo.PackagePath);
            var asmdefs = Directory.EnumerateFiles(package, "*.asmdef*", SearchOption.AllDirectories)
                .Where(p => !Path.GetRelativePath(package, p).Replace('\\', '/').StartsWith("Samples~/", StringComparison.Ordinal))
                .ToList();
            Assert.That(asmdefs, Is.Not.Empty);
            foreach (var path in asmdefs)
                Assert.That(File.ReadAllText(path), Does.Not.Contain(Cfe), Path.GetRelativePath(package, path));
        }

        [Test]
        public void NoSourceOfTheRuntime_UsesCfe()
        {
            var runtime = Repo.Full(Repo.PackagePath + "/Runtime");
            foreach (var path in Directory.EnumerateFiles(runtime, "*.cs", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(path);
                Assert.That(text, Does.Not.Contain("using " + Cfe), Path.GetRelativePath(runtime, path));
                Assert.That(text, Does.Not.Contain(Cfe + "."), Path.GetRelativePath(runtime, path));
            }
        }

        [Test]
        public void SampleEntry_PointsAtTheSample_AndWarnsFirst()
        {
            var samples = PackageJson().GetProperty("samples").EnumerateArray().ToList();
            var entry = samples.Single(s => s.GetProperty("path").GetString() == "Samples~/CSharpFunctionalExtensionsInterop");
            Assert.That(Directory.Exists(Repo.Full(Repo.SamplePath)), Is.True);

            var description = entry.GetProperty("description").GetString();
            StringAssert.StartsWith("Import only into a project that already has " + Cfe, description);
            StringAssert.Contains("CS0246", description);

            // Unity imports a sample to Assets/Samples/<package displayName>/<version>/<sample displayName>.
            var folder = "Assets/Samples/" + PackageJson().GetProperty("displayName").GetString() + "/<version>/"
                         + entry.GetProperty("displayName").GetString();
            StringAssert.Contains(folder, description);
            StringAssert.Contains(folder, Repo.ReadText(Repo.SamplePath + "/README.md"));
        }

        [Test]
        public void SampleReadme_WarnsInItsFirstLines()
        {
            var lines = Repo.ReadLines(Repo.SamplePath + "/README.md");
            var top = string.Join("\n", lines.Take(8));
            StringAssert.Contains("Import this sample only into a project that already has " + Cfe, top);
            StringAssert.Contains("CS0246", top);
            StringAssert.Contains("delete", top);
        }

        [Test]
        public void SampleAssemblyDefinition_ReferencesCfeAsAPrecompiledDll()
        {
            var path = Repo.SamplePath + "/NOPE.Samples.CSharpFunctionalExtensionsInterop.asmdef";
            using var document = JsonDocument.Parse(Repo.ReadText(path));
            var asmdef = document.RootElement;

            Assert.That(asmdef.GetProperty("name").GetString(), Is.EqualTo("NOPE.Samples.CSharpFunctionalExtensionsInterop"));
            Assert.That(asmdef.GetProperty("references").EnumerateArray().Select(r => r.GetString()),
                Is.EquivalentTo(new[] { "NOPE.Runtime", "UniTask" }));
            Assert.That(asmdef.GetProperty("overrideReferences").GetBoolean(), Is.True);
            Assert.That(asmdef.GetProperty("precompiledReferences").EnumerateArray().Select(r => r.GetString()),
                Is.EqualTo(new[] { Cfe + ".dll" }));
            Assert.That(asmdef.GetProperty("autoReferenced").GetBoolean(), Is.True);
            Assert.That(asmdef.GetProperty("defineConstraints").EnumerateArray(), Is.Empty,
                "no define constraint: the sample compiles whenever it is imported (CS0246 says what is missing)");
        }

        [Test]
        public void SampleTaskBridge_CompilesOnlyWithNopeUniTask()
        {
            var text = Repo.ReadText(Repo.SamplePath + "/CfeTaskInterop.cs");
            var code = text.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)).ToList();
            Assert.That(code.First(l => l.Trim().Length > 0).Trim(), Is.EqualTo("#if NOPE_UNITASK"));
            Assert.That(code.Last(l => l.Trim().Length > 0).Trim(), Is.EqualTo("#endif"));
        }
    }
}
