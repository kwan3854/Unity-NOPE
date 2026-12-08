// What only Unity can say about the analyzer that ships in the package (#146): how its DLL is imported
// and which assemblies it is handed to. The diagnostics themselves are checked in the compiler output
// of the probe assemblies next to this folder (.github/scripts/check_analyzer_probe.py).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using Assembly = UnityEditor.Compilation.Assembly;

namespace NOPE.AnalyzerProbe
{
    [TestFixture]
    [Category("UnityOnly")]
    public class AnalyzerImportTests
    {
        private const string AnalyzerPath = "Packages/com.kwanjoong.nope/Runtime/Analyzers/NOPE.Analyzers.dll";
        private const string AnalyzerFile = "NOPE.Analyzers.dll";
        private const string Runtime = "NOPE.Runtime";

        [Test]
        public void Analyzer_Import_HasTheRoslynAnalyzerLabel()
        {
            var guid = AssetDatabase.AssetPathToGUID(AnalyzerPath);
            Assert.IsNotEmpty(guid, AnalyzerPath + " is not an asset of this project");

            CollectionAssert.Contains(AssetDatabase.GetLabels(new GUID(guid)), "RoslynAnalyzer");
        }

        [Test]
        public void Analyzer_Import_IsExcludedFromEveryPlatform()
        {
            var importer = AssetImporter.GetAtPath(AnalyzerPath) as PluginImporter;
            Assert.IsNotNull(importer, AnalyzerPath + " is not imported as a plugin");

            Assert.IsFalse(importer.GetCompatibleWithAnyPlatform(), "Any Platform");
            Assert.IsFalse(importer.GetCompatibleWithEditor(), "Editor");
            var included = new List<string>();
            foreach (var name in Enum.GetNames(typeof(BuildTarget)))
            {
                if (typeof(BuildTarget).GetField(name).IsDefined(typeof(ObsoleteAttribute), false)) continue;
                var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), name);
                if (target == BuildTarget.NoTarget) continue;
                if (importer.GetCompatibleWithPlatform(target)) included.Add(name);
            }

            CollectionAssert.IsEmpty(included, "The analyzer would be copied into a player for these targets");
        }

        [Test]
        public void Analyzer_IsNotAReferenceOfAnyAssembly()
        {
            var precompiled = CompilationPipeline.GetPrecompiledAssemblyPaths(CompilationPipeline.PrecompiledAssemblySources.All);
            CollectionAssert.IsEmpty(precompiled.Where(IsAnalyzer).ToList(), "precompiled assemblies");

            foreach (var assembly in CompilationPipeline.GetAssemblies())
            {
                CollectionAssert.IsEmpty(assembly.compiledAssemblyReferences.Where(IsAnalyzer).ToList(), "references of " + assembly.name);
            }
        }

        [Test]
        public void Analyzer_Reach_IsNopeAndTheAssembliesThatReferenceIt()
        {
            var assemblies = CompilationPipeline.GetAssemblies();
            var reached = assemblies.Where(GetsTheAnalyzer).Select(assembly => assembly.name).ToList();

            CollectionAssert.Contains(reached, Runtime);
            CollectionAssert.Contains(reached, "NOPE.AnalyzerProbe.Raised");
            CollectionAssert.Contains(reached, "NOPE.AnalyzerProbe.WarningsAsErrors");
            CollectionAssert.DoesNotContain(reached, "NOPE.AnalyzerProbe.Unrelated");

            var strangers = assemblies.Where(assembly => GetsTheAnalyzer(assembly) && !Uses(assembly, Runtime, new HashSet<string>())).Select(assembly => assembly.name).ToList();
            CollectionAssert.IsEmpty(strangers, "These assemblies get the analyzer although nothing they reference leads to " + Runtime);

            var missed = assemblies.Where(assembly => assembly.assemblyReferences.Any(reference => reference.name == Runtime) && !GetsTheAnalyzer(assembly)).Select(assembly => assembly.name).ToList();
            CollectionAssert.IsEmpty(missed, "These assemblies reference " + Runtime + " but do not get the analyzer");
        }

        [Test]
        public void WarningsAsErrorsProbe_IsCompiledWithWarningsAsErrors()
        {
            var probe = CompilationPipeline.GetAssemblies().Single(assembly => assembly.name == "NOPE.AnalyzerProbe.WarningsAsErrors");
            var arguments = new List<string>();
            foreach (var file in probe.compilerOptions.ResponseFiles)
            {
                arguments.AddRange(File.ReadAllLines(file).Select(line => line.Trim()));
            }

            CollectionAssert.Contains(arguments, "-warnaserror+", "response files: " + string.Join(", ", probe.compilerOptions.ResponseFiles));
            Assert.IsEmpty(probe.compilerOptions.RoslynAnalyzerRulesetPath ?? "", "The probe must keep the default severities");
        }

        private static bool IsAnalyzer(string path)
        {
            return Path.GetFileName(path) == AnalyzerFile;
        }

        private static bool GetsTheAnalyzer(Assembly assembly)
        {
            var analyzers = assembly.compilerOptions.RoslynAnalyzerDllPaths;
            return analyzers != null && analyzers.Any(IsAnalyzer);
        }

        private static bool Uses(Assembly assembly, string name, HashSet<string> seen)
        {
            if (assembly.name == name) return true;
            if (!seen.Add(assembly.name)) return false;
            return assembly.assemblyReferences.Any(reference => Uses(reference, name, seen));
        }
    }
}
