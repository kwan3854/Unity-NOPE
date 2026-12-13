using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// The Unity probe (Assets/Tests/AnalyzerProbe), which the build copies next to the test assembly: its
    /// sources, and the compiler options Unity derives from the files next to an asmdef (a ruleset, a
    /// csc.rsp, a .globalconfig). The options are parsed by the compiler's own command-line parser, as in
    /// Unity. Nothing here turns a rule on: a probe gets what a project with the same files gets.
    /// </summary>
    internal static class Probe
    {
        public const string UnityFolder = "Assets/Tests/AnalyzerProbe/";

        public static string Folder(params string[] parts)
        {
            return References.OutputPath(new[] { "Probe" }.Concat(parts).ToArray());
        }

        /// <summary>
        /// The sources of one probe assembly, under the paths Unity compiles them from, with the options of
        /// a library and nothing else. It references what a Unity assembly that uses NOPE does, UnityEngine.Object
        /// included (<see cref="UnityObjects"/>). A test adds the files next to the asmdef: <see cref="Ruleset"/>,
        /// <see cref="Options"/> for a csc.rsp, <see cref="WithGlobalConfig"/>.
        /// </summary>
        public static AnalyzerCase Assembly(string folder)
        {
            var probe = AnalyzerCase.Empty().Named("NOPE.AnalyzerProbe." + folder).Referencing(UnityObjects.All).Options(_ => Options());
            var files = Directory.GetFiles(Folder(folder), "*.cs").OrderBy(file => file, StringComparer.Ordinal).ToList();
            if (files.Count == 0) Assert.Fail("No probe sources in " + Folder(folder));
            foreach (var file in files)
            {
                probe.File(UnityFolder + folder + "/" + Path.GetFileName(file), File.ReadAllText(file));
            }

            return probe;
        }

        /// <summary>The options the compiler derives from these command-line arguments; paths are relative to the probe folder.</summary>
        public static CSharpCompilationOptions Options(params string[] arguments)
        {
            var all = new List<string>(arguments) { "/target:library", "Probe.cs" };
            var parsed = CSharpCommandLineParser.Default.Parse(all, Folder(), null);
            var errors = parsed.Errors.Where(error => error.Severity == DiagnosticSeverity.Error).Select(AnalyzerCase.Invariant).ToList();
            if (errors.Count != 0) Assert.Fail("The compiler rejects the arguments " + string.Join(" ", all) + ":\n" + string.Join("\n", errors));
            return parsed.CompilationOptions;
        }

        /// <summary>The ruleset next to the asmdef of <paramref name="folder"/>: Unity passes it as /ruleset.</summary>
        public static CSharpCompilationOptions Ruleset(string folder, params string[] more)
        {
            return Options(new[] { "/ruleset:" + Path.Combine(folder, folder + ".ruleset") }.Concat(more).ToArray());
        }

        /// <summary>The .globalconfig next to the asmdef of <paramref name="folder"/>: Unity passes it as /analyzerconfig.</summary>
        public static AnalyzerCase WithGlobalConfig(this AnalyzerCase probe, string folder)
        {
            var name = folder + ".globalconfig";
            return probe.Config(UnityFolder + folder + "/" + name, File.ReadAllText(Folder(folder, name)));
        }

        /// <summary>The compiled assembly of a case, as a reference for another one.</summary>
        public static MetadataReference Image(AnalyzerCase source)
        {
            using (var stream = new MemoryStream())
            {
                var result = source.Compile().Emit(stream);
                if (!result.Success) Assert.Fail("A referenced assembly does not compile:\n" + string.Join("\n", result.Diagnostics.Select(AnalyzerCase.Invariant)));
                return MetadataReference.CreateFromImage(stream.ToArray());
            }
        }
    }
}
