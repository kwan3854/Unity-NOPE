// Which compiler this Unity version brings, and what that compiler makes of the severity lines a
// project can write for NOPE001 (#146, review of PR #154).
//
// A probe assembly cannot show an error: one compile error ends the Unity run. So these tests start the
// editor's own compiler once per setup, outside Unity's compilation, on a copy of the source of the
// Default probe, with the references Unity hands to that assembly and the analyzer DLL of the package.
// Each run is recorded in the log, whatever its outcome:
//
//   [NOPE compiler probe] compiler | 4.3.1-3.22526.13 (41a5af9d) | DotNetSdkRoslyn/csc.dll | NetCoreRuntime/dotnet
//   [NOPE compiler probe] setup | every analyzer = error; NOPE001 = suggestion in the .globalconfig | nothing | exit 0
//
// .github/scripts/check_analyzer_probe.py reads these lines and puts them in the job summary. A test
// fails only when the outcome is not the one documented for this compiler (Documentation~/analyzers.md, "Severity").
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;
using Assembly = UnityEditor.Compilation.Assembly;
using Debug = UnityEngine.Debug;

namespace NOPE.AnalyzerProbe
{
    [TestFixture]
    [Category("UnityOnly")]
    public class CompilerSeverityTests
    {
        private const string Tag = "[NOPE compiler probe]";
        private const string ProbeAssembly = "NOPE.AnalyzerProbe.Default";
        private const string ProbeSource = "Assets/Tests/AnalyzerProbe/Default/Defaults.cs";
        private const string LoweringRuleset = "Assets/Tests/AnalyzerProbe/WarningsAsErrors/WarningsAsErrors.ruleset";
        private const string AnalyzerFile = "NOPE.Analyzers.dll";
        private const string WorkFolder = "Temp/NopeCompilerProbe";

        private const string EveryAnalyzerAnError = "dotnet_analyzer_diagnostic.severity = error";
        private const string Suggestion = "dotnet_diagnostic.NOPE001.severity = suggestion";

        private const string Warning = "warning";
        private const string Error = "error";
        private const string Nothing = "nothing";

        // From this compiler on, a .globalconfig line that names a rule wins over a line for many rules.
        private static readonly Version NamedLineWinsFrom = new Version(3, 11);

        private static readonly Setup[] Setups =
        {
            new Setup("no severity option", null, _ => Warning),
            new Setup("every analyzer = error", new[] { EveryAnalyzerAnError }, _ => Error),
            new Setup(
                "every analyzer = error; NOPE001 = suggestion in the .globalconfig",
                new[] { EveryAnalyzerAnError, Suggestion },
                compiler => compiler >= NamedLineWinsFrom ? Nothing : Error),
            new Setup("every analyzer = error; NOPE001 Info in a ruleset", new[] { EveryAnalyzerAnError }, _ => Nothing, "-ruleset:\"" + LoweringRuleset + "\""),
            new Setup(
                "every analyzer = error; category-NOPE = suggestion in the .globalconfig",
                new[] { EveryAnalyzerAnError, "dotnet_analyzer_diagnostic.category-NOPE.severity = suggestion" },
                _ => Nothing),
            new Setup("every analyzer = error; -nowarn:NOPE001", new[] { EveryAnalyzerAnError }, _ => Nothing, "-nowarn:NOPE001"),
            new Setup("-warnaserror+", null, _ => Error, "-warnaserror+"),
            new Setup("-warnaserror+; NOPE001 = suggestion in the .globalconfig", new[] { Suggestion }, _ => Nothing, "-warnaserror+"),
            new Setup("-warnaserror+; NOPE001 Info in a ruleset", null, _ => Nothing, "-warnaserror+", "-ruleset:\"" + LoweringRuleset + "\""),
            new Setup("-warnaserror+; -warnaserror-:NOPE001", null, _ => Warning, "-warnaserror+", "-warnaserror-:NOPE001"),
        };

        private static Compiler _compiler;
        private static string _failure;

        private static IEnumerable<string> SetupNames()
        {
            return Setups.Select(setup => setup.Name);
        }

        [OneTimeSetUp]
        public void FindTheCompiler()
        {
            try
            {
                _compiler = Compiler.Find();
                Record("compiler | " + _compiler.VersionText + " | " + _compiler.CompilerPath + " | " + _compiler.HostPath);
            }
            catch (Exception exception)
            {
                _failure = exception.Message;
                Record("compiler | not found | " + exception.Message.Replace("\n", " "));
            }
        }

        [Test]
        public void Compiler_IsFoundInTheEditor_AndSaysItsVersion()
        {
            Assert.IsNull(_failure, _failure);

            Assert.GreaterOrEqual(_compiler.Version, new Version(3, 8), "The analyzer is built against Roslyn 3.8.0: an older compiler cannot load it");
        }

        // The build that Unity ran for this project names its compiler in Library/Bee; Unity 7 compiles
        // through MSBuild and writes no such file. Where the file names a compiler, it is the one found.
        [Test]
        public void Compiler_IsTheOneTheLastScriptCompilationNamed()
        {
            Assert.IsNull(_failure, _failure);

            var named = Compiler.NamedByTheLastCompilation();
            Record("compilation | " + (named.Count == 0 ? "no Library/Bee/*.dag.json names a csc.dll" : string.Join(", ", named)));
            foreach (var path in named)
            {
                Assert.AreEqual(Path.GetFullPath(_compiler.FullCompilerPath), Path.GetFullPath(path), "Unity compiled with another csc.dll than the one this probe runs");
            }
        }

        [TestCaseSource(nameof(SetupNames))]
        public void Compiler_Setup_GivesTheDocumentedOutcome(string name)
        {
            Assert.IsNull(_failure, _failure);
            var setup = Setups.Single(candidate => candidate.Name == name);

            var run = _compiler.Compile(setup, Array.IndexOf(Setups, setup));
            Record("setup | " + setup.Name + " | " + run.Outcome + " | exit " + run.ExitCode);

            CollectionAssert.IsEmpty(run.Problems, "The compile of the probe went wrong, so its outcome says nothing:\n" + run.Output);
            Assert.AreEqual(setup.Expected(_compiler.Version), run.Outcome, "compiler " + _compiler.VersionText + "\n" + run.Output);
            Assert.AreEqual(run.Outcome == Error ? 1 : 0, run.ExitCode, "exit code\n" + run.Output);
        }

        private static void Record(string text)
        {
            Debug.LogFormat(UnityEngine.LogType.Log, UnityEngine.LogOption.NoStacktrace, null, "{0}", Tag + " " + text);
        }

        private sealed class Setup
        {
            public Setup(string name, string[] globalConfig, Func<Version, string> expected, params string[] arguments)
            {
                Name = name;
                GlobalConfig = globalConfig;
                Expected = expected;
                Arguments = arguments;
            }

            public string Name { get; }

            /// <summary>The lines of a .globalconfig handed to the compiler with -analyzerconfig, or null for none.</summary>
            public string[] GlobalConfig { get; }

            /// <summary>What the compiler prints for the ignored result, by compiler version.</summary>
            public Func<Version, string> Expected { get; }

            public string[] Arguments { get; }
        }

        private sealed class Run
        {
            public string Outcome;
            public int ExitCode;
            public string Output;
            public List<string> Problems = new List<string>();
        }

        private sealed class Compiler
        {
            // Unity up to 6000.0 keeps these folders in the editor's Contents (Data on Linux and Windows); later versions moved them.
            private static readonly string[] Roots = { "", "Resources/Scripting" };

            private Compiler(string contents, string compiler, string host)
            {
                Contents = contents;
                FullCompilerPath = compiler;
                FullHostPath = host;
            }

            private string Contents { get; }

            public string FullCompilerPath { get; }

            private string FullHostPath { get; }

            public string CompilerPath => Relative(FullCompilerPath);

            public string HostPath => Relative(FullHostPath);

            /// <summary>The first line of <c>csc -version</c>, such as "4.3.1-3.22526.13 (41a5af9d)".</summary>
            public string VersionText { get; private set; }

            public Version Version { get; private set; }

            public static Compiler Find()
            {
                var contents = EditorApplication.applicationContentsPath.Replace('\\', '/');
                var found = new List<Compiler>();
                foreach (var root in Roots)
                {
                    var folder = root.Length == 0 ? contents : contents + "/" + root;

                    // The compiler in a folder of its own, run by the runtime next to it.
                    Add(found, contents, folder + "/DotNetSdkRoslyn/csc.dll", folder + "/NetCoreRuntime/dotnet");

                    // The compiler of a .NET SDK, run by that SDK's host.
                    var sdks = folder + "/DotNetSdk/sdk";
                    if (!Directory.Exists(sdks)) continue;
                    foreach (var sdk in Directory.GetDirectories(sdks).OrderBy(path => path, StringComparer.Ordinal))
                    {
                        Add(found, contents, sdk.Replace('\\', '/') + "/Roslyn/bincore/csc.dll", folder + "/DotNetSdk/dotnet");
                    }
                }

                if (found.Count != 1)
                {
                    throw new InvalidOperationException(
                        "Expected exactly one compiler in " + contents + ", found " + found.Count + ": " + string.Join(", ", found.Select(candidate => candidate.CompilerPath)) + "\n"
                        + "Folders there: " + string.Join(", ", Folders(contents)) + "\n"
                        + "Folders in Resources/Scripting: " + string.Join(", ", Folders(contents + "/Resources/Scripting")));
                }

                var compiler = found[0];
                var version = Start(compiler.FullHostPath, Quote(compiler.FullCompilerPath) + " -version", out var exitCode).Trim();
                var match = Regex.Match(version, @"^(\d+)\.(\d+)\.(\d+)");
                if (exitCode != 0 || !match.Success) throw new InvalidOperationException(compiler.CompilerPath + " -version: exit " + exitCode + ", output: " + version);
                compiler.VersionText = version.Split('\n')[0].Trim();
                compiler.Version = new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value));
                return compiler;
            }

            /// <summary>The csc.dll paths in the build descriptions of the last script compilation (none on Unity 7).</summary>
            public static List<string> NamedByTheLastCompilation()
            {
                var named = new List<string>();
                if (!Directory.Exists("Library/Bee")) return named;
                const string file = "/csc.dll";
                foreach (var description in Directory.GetFiles("Library/Bee", "*.dag.json"))
                {
                    // These files are large: every csc.dll is looked up, and the path before it is read backwards to the quote or blank it starts after.
                    var text = File.ReadAllText(description);
                    for (var at = text.IndexOf(file, StringComparison.Ordinal); at >= 0; at = text.IndexOf(file, at + 1, StringComparison.Ordinal))
                    {
                        var start = at;
                        while (start > 0 && text[start - 1] != '"' && text[start - 1] != '\\' && !char.IsWhiteSpace(text[start - 1])) start--;
                        var path = text.Substring(start, at + file.Length - start);
                        if (Path.IsPathRooted(path) && !named.Contains(path)) named.Add(path);
                    }
                }

                return named;
            }

            public Run Compile(Setup setup, int index)
            {
                var probe = Assemblies().Single(assembly => assembly.name == ProbeAssembly);
                var analyzer = probe.compilerOptions.RoslynAnalyzerDllPaths.Single(path => Path.GetFileName(path) == AnalyzerFile);
                var folder = WorkFolder + "/" + index;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Directory.CreateDirectory(folder);

                // A copy: the path of the real source in a diagnostic would read as the output of Unity's own compile of the probe.
                var source = folder + "/Probe.cs";
                var lines = File.ReadAllLines(ProbeSource);
                File.WriteAllLines(source, lines);
                var marked = Enumerable.Range(1, lines.Length).Where(number => Regex.IsMatch(lines[number - 1], @"//\s*expect\s+NOPE001\s*$")).ToList();
                Assert.AreEqual(1, marked.Count, ProbeSource + " must have exactly one line marked '// expect NOPE001'");

                var arguments = new List<string>
                {
                    "-nologo",
                    "-preferreduilang:en-US",
                    "-target:library",
                    "-nostdlib+",
                    "-out:" + Quote(folder + "/Probe.dll"),
                    "-analyzer:" + Quote(Physical(analyzer)),
                };
                if (!string.IsNullOrEmpty(probe.compilerOptions.LanguageVersion)) arguments.Add("-langversion:" + probe.compilerOptions.LanguageVersion);
                if (probe.defines.Length != 0) arguments.Add("-define:" + string.Join(";", probe.defines));
                arguments.AddRange(probe.allReferences.Select(reference => "-r:" + Quote(Physical(reference))));
                if (setup.GlobalConfig != null)
                {
                    var config = folder + "/Probe.globalconfig";
                    File.WriteAllText(config, "is_global = true\n" + string.Join("\n", setup.GlobalConfig) + "\n");
                    arguments.Add("-analyzerconfig:" + Quote(config));
                }

                arguments.AddRange(setup.Arguments);
                arguments.Add(Quote(source));
                var response = folder + "/Probe.rsp";
                File.WriteAllLines(response, arguments);

                var run = new Run();
                // -noconfig counts only on the command line: without it the compiler adds the references of its own csc.rsp.
                run.Output = Start(FullHostPath, Quote(FullCompilerPath) + " -noconfig " + Quote("@" + response), out run.ExitCode);

                var kinds = new List<string>();
                foreach (var line in run.Output.Split('\n').Select(text => text.Trim()).Where(text => text.Length != 0))
                {
                    var match = Regex.Match(line, @"Probe\.cs\((\d+),\d+\):\s*(warning|error)\s+(\w+)\s*:");
                    if (match.Success && match.Groups[3].Value == "NOPE001" && int.Parse(match.Groups[1].Value) == marked[0])
                    {
                        kinds.Add(match.Groups[2].Value);
                    }
                    else if (Regex.IsMatch(line, @"\berror\b|\bNOPE\d{3}\b"))
                    {
                        run.Problems.Add(line);
                    }
                }

                if (kinds.Count > 1) run.Problems.Add("NOPE001 is printed " + kinds.Count + " times for line " + marked[0]);
                run.Outcome = kinds.Count == 0 ? Nothing : kinds[0];
                return run;
            }

            private static void Add(List<Compiler> found, string contents, string compiler, string host)
            {
                if (!File.Exists(compiler)) return;
                if (!File.Exists(host)) host += ".exe";
                if (File.Exists(host)) found.Add(new Compiler(contents, compiler, host));
            }

            /// <summary>
            /// Unity names a file of a package by the package's name (Packages/com.kwanjoong.nope/...). Inside
            /// the Editor that name opens the file, so File.Exists says nothing here; the compiler is another
            /// process and needs the place on disk.
            /// </summary>
            private static string Physical(string path)
            {
                var logical = path.Replace('\\', '/');
                if (!logical.StartsWith("Packages/", StringComparison.Ordinal)) return path;
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(logical);
                if (package == null) return Path.GetFullPath(path);
                return package.resolvedPath.Replace('\\', '/') + logical.Substring(("Packages/" + package.name).Length);
            }

            private static string[] Folders(string path)
            {
                return Directory.Exists(path) ? Directory.GetDirectories(path).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray() : new string[0];
            }

            private string Relative(string path)
            {
                return path.StartsWith(Contents + "/", StringComparison.Ordinal) ? path.Substring(Contents.Length + 1) : path;
            }

            private static string Quote(string text)
            {
                return "\"" + text + "\"";
            }

            // Obsolete in Unity 7, which points at GetProjects. That API lists no analyzers; this one still does.
            private static Assembly[] Assemblies()
            {
#pragma warning disable CS0618
                return CompilationPipeline.GetAssemblies();
#pragma warning restore CS0618
            }

            /// <summary>Runs a program in the project folder and returns everything it wrote.</summary>
            private static string Start(string program, string arguments, out int exitCode)
            {
                var output = new StringBuilder();
                var info = new ProcessStartInfo(program, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                };
                using (var process = new Process { StartInfo = info })
                {
                    DataReceivedEventHandler collect = (sender, e) =>
                    {
                        if (e.Data == null) return;
                        lock (output) output.Append(e.Data).Append('\n');
                    };
                    process.OutputDataReceived += collect;
                    process.ErrorDataReceived += collect;
                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    if (!process.WaitForExit(180000))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch (InvalidOperationException)
                        {
                        }

                        throw new InvalidOperationException(program + " " + arguments + " did not finish in 180 s");
                    }

                    process.WaitForExit();
                    exitCode = process.ExitCode;
                }

                lock (output) return output.ToString();
            }
        }
    }
}
