// What only Unity can say about the analyzer that ships in the package (#146): how its DLL is imported
// and which assemblies it is handed to. The diagnostics themselves are checked in the compiler output
// of the probe assemblies next to this folder (.github/scripts/check_analyzer_probe.py).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
            // The GUID type is not named: it is UnityEditor.GUID up to Unity 6 and UnityEngine.GUID in Unity 7.
            var guid = AssetDatabase.GUIDFromAssetPath(AnalyzerPath);
            Assert.IsFalse(guid.Empty(), AnalyzerPath + " is not an asset of this project");

            CollectionAssert.Contains(AssetDatabase.GetLabels(guid), "RoslynAnalyzer");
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

            foreach (var assembly in Assemblies())
            {
                CollectionAssert.IsEmpty(assembly.compiledAssemblyReferences.Where(IsAnalyzer).ToList(), "references of " + assembly.name);
            }
        }

        [Test]
        public void Analyzer_Reach_IsNopeAndTheAssembliesThatReferenceIt()
        {
            var assemblies = Assemblies();
            var reached = assemblies.Where(GetsTheAnalyzer).Select(assembly => assembly.name).ToList();

            CollectionAssert.Contains(reached, Runtime);
            CollectionAssert.Contains(reached, "NOPE.AnalyzerProbe.Default");
            CollectionAssert.Contains(reached, "NOPE.AnalyzerProbe.Raised");
            CollectionAssert.Contains(reached, "NOPE.AnalyzerProbe.WarningsAsErrors");
            CollectionAssert.DoesNotContain(reached, "NOPE.AnalyzerProbe.Unrelated");

            var strangers = assemblies.Where(assembly => GetsTheAnalyzer(assembly) && !Uses(assembly, Runtime, new HashSet<string>())).Select(assembly => assembly.name).ToList();
            CollectionAssert.IsEmpty(strangers, "These assemblies get the analyzer although nothing they reference leads to " + Runtime);

            var missed = assemblies.Where(assembly => assembly.assemblyReferences.Any(reference => reference.name == Runtime) && !GetsTheAnalyzer(assembly)).Select(assembly => assembly.name).ToList();
            CollectionAssert.IsEmpty(missed, "These assemblies reference " + Runtime + " but do not get the analyzer");
        }

        // The probe of the default severities proves something only if nothing next to it sets a severity.
        [Test]
        public void DefaultProbe_HasNoRulesetAndNoWarningOptions()
        {
            var probe = Assemblies().Single(assembly => assembly.name == "NOPE.AnalyzerProbe.Default");

            Assert.IsEmpty(probe.compilerOptions.RoslynAnalyzerRulesetPath ?? "", "The probe must keep the default severities");
            var options = Arguments(probe).Where(argument => Regex.IsMatch(argument, "^[-/](warnaserror|nowarn|ruleset|analyzerconfig)", RegexOptions.IgnoreCase)).ToList();
            CollectionAssert.IsEmpty(options, "The probe must be compiled without options that change a severity");
        }

        [Test]
        public void WarningsAsErrorsProbe_IsCompiledWithWarningsAsErrors()
        {
            var probe = Assemblies().Single(assembly => assembly.name == "NOPE.AnalyzerProbe.WarningsAsErrors");
            var arguments = Arguments(probe);

            Assert.IsTrue(arguments.Any(argument => Regex.IsMatch(argument, "^[-/]warnaserror\\+?$")), "No -warnaserror+ in the response files of the probe: " + string.Join(" ", arguments));
        }

        private static List<string> Arguments(Assembly assembly)
        {
            return ResponseFiles(assembly)
                .SelectMany(file => File.ReadAllLines(file))
                .SelectMany(line => line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                .ToList();
        }

        // Obsolete in Unity 7, which points at GetProjects. That API lists no analyzers; this one still does.
        private static Assembly[] Assemblies()
        {
#pragma warning disable CS0618
            return CompilationPipeline.GetAssemblies();
#pragma warning restore CS0618
        }

#if UNITY_7000_0_OR_NEWER
        // Unity 7 compiles through MSBuild and reports no response files in compilerOptions. The project it
        // generates for the assembly names the file it hands to the compiler.
        private static List<string> ResponseFiles(Assembly assembly)
        {
            var project = CompilationPipeline.GetProjects(ProjectTarget.Editor).Single(candidate => candidate.name == assembly.name);
            var root = Directory.GetCurrentDirectory() + "/";
            return Regex.Matches(File.ReadAllText(project.projectFilePath), "<CompilerResponseFile>(.*?)</CompilerResponseFile>")
                .Cast<Match>()
                .Select(match => match.Groups[1].Value.Replace("$(SolutionDir)", root))
                .ToList();
        }
#else
        private static List<string> ResponseFiles(Assembly assembly)
        {
            return assembly.compilerOptions.ResponseFiles.ToList();
        }
#endif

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
