#if REAL_COMPILER
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The rows of <see cref="SeverityRow"/> on command-line compilers (csc of Microsoft.Net.Compilers.Toolset),
    /// with the analyzer DLL that ships in the package. The kit is checked against the same rows
    /// (SeverityTableTests), so the two cannot drift apart again (review of PR #154).
    ///
    /// The compiler of the project's own version runs every row. The other versions of a project run
    /// the rows around the change of Roslyn 3.11 (build/NOPE.AnalyzerTests.targets says which versions).
    /// What a compiler reported is read from its error log, where a suggestion shows as well; the console
    /// output and the exit code are checked against it.
    /// </summary>
    [TestFixture]
    public class RealCompilerTests
    {
        private static string Metadata(string key)
        {
            return typeof(RealCompilerTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == key).Value;
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            foreach (var version in Metadata("RealCompilerVersions").Split(';'))
            {
                foreach (var row in SeverityRow.All)
                {
                    if (version == HostTests.Declared() || row.IsAroundTheChange) yield return new TestCaseData(version, row.Name);
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void RealCompiler_Row_IsWhatTheTableSays(string version, string name)
        {
            var row = SeverityRow.Named(name);

            var run = Compile(version, row);

            Assert.AreEqual(row.Expected(Version.Parse(version)), run.Reported, "csc " + version + ", error log\n" + run.Output);
            var printed = Regex.Matches(run.Output, @"\): (error|warning) (NOPE\d{3})").Cast<Match>().Select(match => match.Groups[2].Value + " " + match.Groups[1].Value).ToList();
            var expectedOnTheConsole = run.Reported.EndsWith(" Error", StringComparison.Ordinal) ? new[] { "NOPE001 error" }
                : run.Reported.EndsWith(" Warning", StringComparison.Ordinal) ? new[] { "NOPE001 warning" }
                : new string[0];
            CollectionAssert.AreEqual(expectedOnTheConsole, printed, "csc " + version + ", console\n" + run.Output);
            Assert.AreEqual(run.Reported.EndsWith(" Error", StringComparison.Ordinal) ? 1 : 0, run.ExitCode, "csc " + version + ", exit code\n" + run.Output);
        }

        [Test]
        public void RealCompiler_Versions_AreTheOnesTheProjectNames()
        {
            foreach (var version in Metadata("RealCompilerVersions").Split(';'))
            {
                var first = Start(CompilerPath(version), new[] { "-version" }, Path.GetTempPath(), out var exitCode).Trim();

                Assert.AreEqual(0, exitCode, first);
                StringAssert.StartsWith(version + "-", first, "csc of Microsoft.Net.Compilers.Toolset " + version);
            }

            CollectionAssert.Contains(Metadata("RealCompilerVersions").Split(';'), HostTests.Declared(), "the compiler of the project's own version");
        }

        private sealed class Result
        {
            public string Reported;
            public string Output;
            public int ExitCode;
        }

        private static string CompilerPath(string version)
        {
            var tasks = Path.Combine(Metadata("RealCompilerPackages"), version, "tasks");
            var found = Directory.Exists(tasks) ? Directory.GetFiles(tasks, "csc.dll", SearchOption.AllDirectories).Where(path => Path.GetFileName(Path.GetDirectoryName(path)) == "bincore").ToList() : new List<string>();
            if (found.Count != 1) Assert.Fail("Expected one bincore/csc.dll under " + tasks + ", found " + found.Count + ". The package is downloaded by the restore of this project.");
            return found[0];
        }

        private static Result Compile(string version, SeverityRow row)
        {
            var folder = Path.Combine(Path.GetTempPath(), "nope-real-compiler-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "Game.cs"), World.With(SeverityRow.Source));
                var ruleset = Probe.Folder("WarningsAsErrors", "WarningsAsErrors.ruleset");
                var arguments = new List<string>
                {
                    "-noconfig",
                    "-nologo",
                    "-preferreduilang:en-US",
                    "-target:library",
                    "-nostdlib+",
                    "-langversion:9.0",
                    "-out:Game.dll",
                    "-errorlog:Game.sarif",
                    "-r:" + References.OutputPath("References", "netstandard.dll"),
                    "-r:" + References.OutputPath("NOPE.Runtime.dll"),
                    "-r:" + References.OutputPath("References", "UniTask.dll"),
                    "-r:" + References.OutputPath("UnityEngine.Stubs.dll"),
                    "-analyzer:" + References.OutputPath("Package", "NOPE.Analyzers.dll"),
                };
                foreach (var file in row.Files)
                {
                    var path = Path.Combine(folder, file.Key.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, file.Value);
                    arguments.Add("-analyzerconfig:" + path);
                }

                arguments.AddRange(row.Arguments.Select(argument => argument.Replace(SeverityRow.LoweringRuleset, ruleset)));

                // The full path: an .editorconfig applies to the files under its own folder, by the path the
                // compiler was given, and a temporary folder may be reached through a link.
                arguments.Add(Path.Combine(folder, "Game.cs"));

                var result = new Result();
                result.Output = Start(CompilerPath(version), arguments, folder, out result.ExitCode);
                var compilerErrors = Regex.Matches(result.Output, @"error (CS\d+)[^\n]*").Cast<Match>().Select(match => match.Value).ToList();
                CollectionAssert.IsEmpty(compilerErrors, "csc " + version + " could not compile the case:\n" + result.Output);
                var log = Path.Combine(folder, "Game.sarif");
                Assert.IsTrue(File.Exists(log), "csc " + version + " wrote no error log:\n" + result.Output);
                result.Reported = string.Join(", ", Reported(File.ReadAllText(log)));
                return result;
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        /// <summary>The NOPE results of an error log (SARIF 1 or 2), as "NOPE001 Warning": a result without a level is a warning, a note is Info.</summary>
        private static List<string> Reported(string sarif)
        {
            var reported = new List<string>();
            using (var document = JsonDocument.Parse(sarif))
            {
                foreach (var run in document.RootElement.GetProperty("runs").EnumerateArray())
                {
                    if (!run.TryGetProperty("results", out var results)) continue;
                    foreach (var result in results.EnumerateArray())
                    {
                        var id = result.GetProperty("ruleId").GetString();
                        if (!id.StartsWith("NOPE", StringComparison.Ordinal)) continue;
                        if (result.TryGetProperty("suppressionStates", out _) || result.TryGetProperty("suppressions", out _)) continue;
                        var level = result.TryGetProperty("level", out var value) ? value.GetString() : "warning";
                        reported.Add(id + " " + (level == "error" ? "Error" : level == "warning" ? "Warning" : level == "note" ? "Info" : level));
                    }
                }
            }

            reported.Sort(StringComparer.Ordinal);
            return reported;
        }

        /// <summary>Runs <c>dotnet csc.dll</c> on the newest installed runtime: these compilers were built for runtimes that CI no longer installs.</summary>
        private static string Start(string compiler, IEnumerable<string> arguments, string folder, out int exitCode)
        {
            var host = Process.GetCurrentProcess().MainModule?.FileName;
            if (host == null || !Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) host = "dotnet";
            var info = new ProcessStartInfo(host)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = folder,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            info.ArgumentList.Add(compiler);
            foreach (var argument in arguments) info.ArgumentList.Add(argument);
            info.Environment["DOTNET_ROLL_FORWARD"] = "LatestMajor";
            info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
            info.Environment.Remove("DOTNET_STARTUP_HOOKS");

            var output = new StringBuilder();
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
                if (!process.WaitForExit(120000))
                {
                    process.Kill();
                    Assert.Fail("csc did not finish in 120 s: " + compiler);
                }

                process.WaitForExit();
                exitCode = process.ExitCode;
            }

            lock (output) return output.ToString();
        }
    }
}
#endif
