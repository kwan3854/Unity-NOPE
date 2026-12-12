using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace NOPE.Tools.BehaviorMutants
{
    /// <summary>
    /// Calls <c>.github/scripts/cs_source.py</c> to lex C# sources and delimit every member declaration, handling
    /// strings, verbatim strings, interpolated strings, raw strings, char literals, comments and preprocessor
    /// directives. Results are cached by source text so checking the whole catalogue invokes Python once.
    /// </summary>
    internal static class CsSource
    {
        private static readonly string ScriptRelativePath = Path.Combine(".github", "scripts", "cs_source.py");
        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly ConcurrentDictionary<string, Analysis> Cache = new ConcurrentDictionary<string, Analysis>(StringComparer.Ordinal);
        private static readonly Lazy<PythonCommand> Python = new Lazy<PythonCommand>(ResolvePython);
        private static readonly Lazy<string> ScriptPath = new Lazy<string>(ResolveScriptPath);

        /// <summary>Tokenizes and caches every source not yet cached in a single Python invocation.</summary>
        public static void Preload(IEnumerable<string> sources)
        {
            var pending = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in sources)
            {
                if (source == null || Cache.ContainsKey(source) || !seen.Add(source)) continue;
                pending.Add(source);
            }

            if (pending.Count == 0) return;

            var payload = JsonSerializer.Serialize(pending);
            var response = Invoke(payload);
            using var document = JsonDocument.Parse(response);
            var results = document.RootElement;
            if (results.ValueKind != JsonValueKind.Array || results.GetArrayLength() != pending.Count)
            {
                throw new InvalidOperationException("cs_source.py --member-spans returned an unexpected payload.");
            }

            var index = 0;
            foreach (var entry in results.EnumerateArray())
            {
                var source = pending[index++];
                if (entry.TryGetProperty("error", out var error))
                {
                    Cache.TryAdd(source, Analysis.Failed(error.GetString()));
                    continue;
                }

                var spans = ReadSpans(entry.GetProperty("spans"));
                var trivia = ReadSpans(entry.GetProperty("trivia"));
                Cache.TryAdd(source, Analysis.Succeeded(spans, BlankTrivia(source, trivia)));
            }
        }

        /// <summary>Returns the cached member spans and comment/directive-blanked view of <paramref name="source"/>.</summary>
        public static Analysis Analyze(string source)
        {
            if (Cache.TryGetValue(source, out var cached)) return cached;
            Preload(new[] { source });
            return Cache[source];
        }

        private static IReadOnlyList<TextSpan> ReadSpans(JsonElement element)
        {
            var spans = new List<TextSpan>(element.GetArrayLength());
            foreach (var pair in element.EnumerateArray())
            {
                spans.Add(new TextSpan(pair[0].GetInt32(), pair[1].GetInt32()));
            }

            return spans;
        }

        private static string BlankTrivia(string source, IReadOnlyList<TextSpan> trivia)
        {
            if (trivia.Count == 0) return source;
            var chars = source.ToCharArray();
            foreach (var span in trivia)
            {
                for (var i = span.Start; i < span.End && i < chars.Length; i++)
                {
                    if (chars[i] != '\n' && chars[i] != '\r') chars[i] = ' ';
                }
            }

            return new string(chars);
        }

        private static string Invoke(string jsonInput)
        {
            var python = Python.Value;
            var start = new ProcessStartInfo(python.FileName)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = Utf8NoBom,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                UseShellExecute = false,
            };
            foreach (var argument in python.PrefixArguments) start.ArgumentList.Add(argument);
            start.ArgumentList.Add("-B");
            start.ArgumentList.Add(ScriptPath.Value);
            start.ArgumentList.Add("--member-spans");
            start.Environment["PYTHONUTF8"] = "1";

            using var process = new Process { StartInfo = start };
            process.Start();
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            process.StandardInput.Write(jsonInput);
            process.StandardInput.Close();

            if (!process.WaitForExit((int)Timeout.TotalMilliseconds))
            {
                process.Kill(true);
                process.WaitForExit();
                throw new InvalidOperationException("cs_source.py --member-spans timed out after " + Timeout.TotalSeconds + "s.");
            }

            var stdout = stdoutTask.GetAwaiter().GetResult();
            var stderr = stderrTask.GetAwaiter().GetResult();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException("cs_source.py --member-spans failed (exit " + process.ExitCode + "): " + stderr.Trim());
            }

            return stdout;
        }

        private static string ResolveScriptPath()
        {
            var roots = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (var start in roots.Where(path => !string.IsNullOrEmpty(path)))
            {
                for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
                {
                    var candidate = Path.Combine(directory.FullName, ScriptRelativePath);
                    if (File.Exists(candidate)) return candidate;
                }
            }

            throw new InvalidOperationException("Cannot locate " + ScriptRelativePath + " above the working directory or test directory.");
        }

        private static PythonCommand ResolvePython()
        {
            var candidates = new[]
            {
                new PythonCommand("python3", Array.Empty<string>()),
                new PythonCommand("python", Array.Empty<string>()),
                new PythonCommand("py", new[] { "-3" }),
            };

            foreach (var candidate in candidates)
            {
                if (IsPython3(candidate)) return candidate;
            }

            throw new InvalidOperationException("Python 3 is required to run " + ScriptRelativePath + " (tried python3, python, py -3).");
        }

        private static bool IsPython3(PythonCommand candidate)
        {
            try
            {
                var start = new ProcessStartInfo(candidate.FileName)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };
                foreach (var argument in candidate.PrefixArguments) start.ArgumentList.Add(argument);
                start.ArgumentList.Add("--version");

                using var process = new Process { StartInfo = start };
                process.Start();
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(10000))
                {
                    process.Kill(true);
                    process.WaitForExit();
                    return false;
                }

                var version = (stdout.GetAwaiter().GetResult() + " " + stderr.GetAwaiter().GetResult()).Trim();
                return process.ExitCode == 0 && version.StartsWith("Python 3.", StringComparison.Ordinal);
            }
            catch (Exception error) when (error is Win32Exception || error is FileNotFoundException)
            {
                return false;
            }
        }

        internal readonly struct TextSpan
        {
            public TextSpan(int start, int end)
            {
                Start = start;
                End = end;
            }

            public int Start { get; }

            public int End { get; }
        }

        internal sealed class Analysis
        {
            private Analysis(string error, IReadOnlyList<TextSpan> memberSpans, string codeView)
            {
                Error = error;
                MemberSpans = memberSpans;
                CodeView = codeView;
            }

            public string Error { get; }

            public IReadOnlyList<TextSpan> MemberSpans { get; }

            public string CodeView { get; }

            public static Analysis Failed(string error) => new Analysis(error, Array.Empty<TextSpan>(), null);

            public static Analysis Succeeded(IReadOnlyList<TextSpan> memberSpans, string codeView) => new Analysis(null, memberSpans, codeView);
        }

        private sealed class PythonCommand
        {
            public PythonCommand(string fileName, string[] prefixArguments)
            {
                FileName = fileName;
                PrefixArguments = prefixArguments;
            }

            public string FileName { get; }

            public string[] PrefixArguments { get; }
        }
    }
}
