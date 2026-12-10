using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// Generates the UniTask and Awaitable overloads of the runtime from one template per operation (#101,
    /// docs/design/02-async-architecture.md A-9). The generated blocks stay in the runtime files, next to the
    /// hand-written synchronous code; README.md describes the templates. Run in the repository:
    ///
    ///   check      exit code 1 when a generated block differs from its template, a file and its template no longer
    ///              match, a backend #if is hand-written outside HandWritten, a hand-written twin is not its UniTask
    ///              file with the backend names swapped, or a file holds a merge conflict marker; nothing is written
    ///   generate   rewrites the generated blocks from the templates (and reports the same problems)
    ///   list       every generated overload: file, backend, signature, shape, fast path
    /// </summary>
    internal static class Program
    {
        internal const string Usage = "usage: AsyncOverloads check | generate | list   (run inside the repository; README.md in dotnet/tools/AsyncOverloads)";

        internal static int Main(string[] args)
        {
            if (args.Length != 1 || (args[0] != "check" && args[0] != "generate" && args[0] != "list"))
            {
                Console.Error.WriteLine(Usage);
                return 2;
            }

            string root;
            try
            {
                root = FindRepositoryRoot(Directory.GetCurrentDirectory());
            }
            catch (InvalidOperationException e)
            {
                Console.Error.WriteLine(e.Message);
                return 2;
            }

            return args[0] == "list" ? List(root, Console.Out, Console.Error) : Run(root, args[0] == "generate", Console.Out, Console.Error);
        }

        /// <summary>
        /// Checks (or, with <paramref name="write"/>, regenerates) every runtime file. Returns the exit code.
        /// <paramref name="handWritten"/> replaces <see cref="HandWritten.Entries"/> (tests).
        /// </summary>
        internal static int Run(string root, bool write, TextWriter output, TextWriter error, IReadOnlyList<HandWritten.Entry> handWritten = null)
        {
            handWritten ??= HandWritten.Entries;
            var problems = new List<string>();
            var unreadable = new HashSet<string>(StringComparer.Ordinal);
            var templates = ReadTemplates(root, problems, unreadable);
            var runtime = Path.Combine(root, "Packages", "Unity-NOPE", "Runtime");
            var core = Path.Combine(runtime, "Core");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var handWrittenFound = new Dictionary<(string, string), int>();
            var written = 0;
            foreach (var file in Directory.EnumerateFiles(runtime, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                var runtimePath = Relative(runtime, file);
                var name = "Packages/Unity-NOPE/Runtime/" + runtimePath;
                var original = File.ReadAllText(file);
                var text = original.Replace("\r\n", "\n", StringComparison.Ordinal);
                string templatePath = null;
                string candidate = null;
                if (runtimePath.StartsWith("Core/", StringComparison.Ordinal))
                {
                    candidate = RuntimeFile.TemplatePathOf(Relative(core, file));
                    if (templates.ContainsKey(candidate)) templatePath = candidate;
                }

                var layout = RuntimeFile.Read(text, name, templatePath, candidate, candidate != null && unreadable.Contains(candidate));
                problems.AddRange(layout.Problems);
                foreach (var hand in layout.HandWritten)
                {
                    var key = (runtimePath, hand.Condition);
                    handWrittenFound[key] = handWrittenFound.TryGetValue(key, out var count) ? count + 1 : 1;
                    if (!handWritten.Any(e => e.Path == runtimePath && e.Condition == hand.Condition))
                    {
                        problems.Add(name + "(" + hand.Line + "): a hand-written '#" + hand.Keyword + " " + hand.Condition + "'. Async overloads are generated: add them to the template"
                            + " of their operation (dotnet/tools/AsyncOverloads/README.md). Code that cannot be generated is listed, with its reason, in dotnet/tools/AsyncOverloads/HandWritten.cs.");
                    }
                }

                var conflict = RuntimeFile.ConflictMarkers(layout);
                if (conflict.Outside >= 0)
                {
                    problems.Add(name + "(" + (conflict.Outside + 1) + "): a merge conflict marker in hand-written lines: resolve it in this file (`generate` keeps hand-written"
                        + " lines as they are). A conflict in a generated block is resolved in its template, then `generate` (CONTRIBUTING.md, \"Merge conflicts\").");
                }

                if (templatePath == null) continue;
                seen.Add(templatePath);
                if (layout.Problems.Count > 0) continue;
                if (layout.Pairs.Count == 0)
                {
                    problems.Add(name + ": no generated blocks, but Templates/" + templatePath + " exists. Mark the blocks the template fills (README.md, \"Adding an operation\").");
                    continue;
                }

                string generated;
                try
                {
                    generated = RuntimeFile.Generate(layout, templates[templatePath], templatePath, name, problems);
                }
                catch (TemplateException e)
                {
                    problems.Add(e.Message);
                    continue;
                }

                if (generated == null || generated == text) continue;
                var readBack = RuntimeFile.Read(generated, name, templatePath);
                if (readBack.Problems.Count > 0 || readBack.Pairs.Count != layout.Pairs.Count)
                {
                    // The template's own text broke the layout (an unbalanced #if or #endif, a marker, a backend #if): blame
                    // the template, and write nothing.
                    var why = readBack.Problems.Count > 0 ? readBack.Problems[0] : readBack.Pairs.Count + " pair(s) instead of " + layout.Pairs.Count;
                    problems.Add("dotnet/tools/AsyncOverloads/Templates/" + templatePath + ": what it generates for " + name + " is not a valid layout, so nothing was"
                        + " written or compared. Check the template's #if and #endif lines. In the generated text: " + why);
                    continue;
                }

                if (write)
                {
                    var crlf = original.Contains("\r\n", StringComparison.Ordinal);
                    File.WriteAllText(file, crlf ? generated.Replace("\n", "\r\n", StringComparison.Ordinal) : generated);
                    output.WriteLine("generated " + name);
                    written++;
                }
                else if (conflict.InBlock >= 0)
                {
                    // generate rewrites the block, conflict and all: say so instead of showing the first differing line.
                    problems.Add(name + "(" + (conflict.InBlock + 1) + "): a merge conflict marker in a generated block. Resolve the conflict in Templates/" + templatePath
                        + " only, then run `generate`: it rewrites the block. Never merge a generated block by hand (CONTRIBUTING.md, \"Merge conflicts\").");
                }
                else
                {
                    problems.Add(Difference(name, templatePath, text, generated));
                }
            }

            foreach (var templatePath in templates.Keys)
            {
                if (!seen.Contains(templatePath))
                {
                    problems.Add("dotnet/tools/AsyncOverloads/Templates/" + templatePath + ": no runtime file Packages/Unity-NOPE/Runtime/Core/"
                        + templatePath.Substring(0, templatePath.Length - ".template".Length) + ".cs");
                }
            }

            foreach (var entry in handWritten)
            {
                handWrittenFound.TryGetValue((entry.Path, entry.Condition), out var count);
                if (count != entry.Count)
                {
                    problems.Add("dotnet/tools/AsyncOverloads/HandWritten.cs: Packages/Unity-NOPE/Runtime/" + entry.Path + " has " + count + " hand-written '#if "
                        + entry.Condition + "', the list says " + entry.Count + ". Update or remove the entry.");
                }
            }

            CheckTwins(runtime, handWritten, problems);

            foreach (var problem in problems) error.WriteLine(problem);
            if (problems.Count > 0)
            {
                error.WriteLine(problems.Count + " problem(s). Fix the template or the file, then run in dotnet/: dotnet run -c Release --project tools/AsyncOverloads -- generate");
                return 1;
            }

            output.WriteLine(write
                ? "generated blocks are up to date (" + written + " file(s) written, " + templates.Count + " template(s))"
                : "generated blocks are up to date (" + templates.Count + " template(s))");
            return 0;
        }

        /// <summary>Prints every generated overload with its shape. Returns the exit code.</summary>
        internal static int List(string root, TextWriter output, TextWriter error)
        {
            var problems = new List<string>();
            var templates = ReadTemplates(root, problems);
            if (problems.Count > 0)
            {
                foreach (var problem in problems) error.WriteLine(problem);
                return 1;
            }

            var totals = new Dictionary<Backend, int>();
            var shapes = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var fastPaths = 0;
            output.WriteLine("file\tbackend\tmethod\tshape\tfast path");
            foreach (var pair in templates)
            {
                var file = pair.Key.Substring(0, pair.Key.Length - ".template".Length) + ".cs";
                var template = pair.Value;
                foreach (var backend in Backend.All)
                {
                    List<Overload> overloads;
                    try
                    {
                        overloads = Overload.Scan(template, backend);
                    }
                    catch (TemplateException e)
                    {
                        error.WriteLine(e.Message);
                        return 1;
                    }

                    foreach (var overload in overloads)
                    {
                        output.WriteLine(file + "\t" + backend.Name + "\t" + overload.Signature + "\t" + overload.Shape + "\t" + (overload.FastPath ? "yes" : string.Empty));
                        totals[backend] = totals.TryGetValue(backend, out var n) ? n + 1 : 1;
                        var shape = backend.Name + ", " + overload.Shape;
                        shapes[shape] = shapes.TryGetValue(shape, out var m) ? m + 1 : 1;
                        if (overload.FastPath) fastPaths++;
                    }
                }
            }

            foreach (var shape in shapes) output.WriteLine(shape.Key + ": " + shape.Value);
            foreach (var backend in Backend.All)
            {
                totals.TryGetValue(backend, out var n);
                output.WriteLine(backend.Name + ": " + n + " public overloads");
            }

            output.WriteLine("with #82's fast path: " + fastPaths);
            return 0;
        }

        /// <summary>
        /// The templates, keyed by their path relative to Templates/ (with '/'). A template that cannot be read is a
        /// problem, and its path goes into <paramref name="unreadable"/> when given.
        /// </summary>
        internal static SortedDictionary<string, Template> ReadTemplates(string root, List<string> problems, ISet<string> unreadable = null)
        {
            var directory = Path.Combine(root, "dotnet", "tools", "AsyncOverloads", "Templates");
            var templates = new SortedDictionary<string, Template>(StringComparer.Ordinal);
            if (!Directory.Exists(directory))
            {
                problems.Add("no directory dotnet/tools/AsyncOverloads/Templates");
                return templates;
            }

            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                var path = Relative(directory, file);
                if (!path.EndsWith(".template", StringComparison.Ordinal))
                {
                    problems.Add("dotnet/tools/AsyncOverloads/Templates/" + path + ": not a .template file");
                    continue;
                }

                try
                {
                    templates[path] = Template.Parse(File.ReadAllText(file), "dotnet/tools/AsyncOverloads/Templates/" + path);
                }
                catch (TemplateException e)
                {
                    problems.Add(e.Message);
                    unreadable?.Add(path);
                }
            }

            return templates;
        }

        internal static string FindRepositoryRoot(string start)
        {
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "Packages", "Unity-NOPE", "Runtime"))
                    && Directory.Exists(Path.Combine(directory.FullName, "dotnet", "tools", "AsyncOverloads")))
                {
                    return directory.FullName;
                }
            }

            throw new InvalidOperationException("Run this tool inside the repository (no Packages/Unity-NOPE/Runtime and dotnet/tools/AsyncOverloads above the current directory).");
        }

        private static string Difference(string name, string templatePath, string actual, string expected)
        {
            var a = actual.Split('\n');
            var e = expected.Split('\n');
            var i = 0;
            while (i < a.Length && i < e.Length && a[i] == e[i]) i++;
            var found = i < a.Length ? a[i] : null;
            var wanted = i < e.Length ? e[i] : null;
            var whitespace = found != null && wanted != null && found.Trim() == wanted.Trim() ? " (the lines differ in whitespace only)" : string.Empty;
            return name + "(" + (i + 1) + "): differs from what Templates/" + templatePath + " generates: the template changed without `generate`,"
                + " the block was edited by hand, or a pair of blocks was moved (pairs are matched by position: move the @block in the template instead)."
                + " Change the template, then run `generate`." + whitespace
                + "\n    file:      " + Shown(found) + "\n    generated: " + Shown(wanted);
        }

        /// <summary>Compares each hand-written twin (<see cref="HandWritten.Entry.TwinOf"/>) with its UniTask file.</summary>
        private static void CheckTwins(string runtime, IReadOnlyList<HandWritten.Entry> handWritten, List<string> problems)
        {
            foreach (var twin in handWritten.Where(e => e.TwinOf != null))
            {
                var source = handWritten.FirstOrDefault(e => e.Path == twin.TwinOf);
                if (source == null)
                {
                    problems.Add("dotnet/tools/AsyncOverloads/HandWritten.cs: " + twin.Path + " is the twin of " + twin.TwinOf + ", which has no entry.");
                    continue;
                }

                var twinFile = Path.Combine(runtime, twin.Path);
                var sourceFile = Path.Combine(runtime, source.Path);

                // A missing file is reported by its entry's count.
                if (!File.Exists(twinFile) || !File.Exists(sourceFile)) continue;
                var problem = Twin.Compare(
                    "Packages/Unity-NOPE/Runtime/" + twin.Path,
                    File.ReadAllText(twinFile).Replace("\r\n", "\n", StringComparison.Ordinal),
                    "Packages/Unity-NOPE/Runtime/" + source.Path,
                    File.ReadAllText(sourceFile).Replace("\r\n", "\n", StringComparison.Ordinal),
                    source.Condition,
                    twin.Condition);
                if (problem != null) problems.Add(problem);
            }
        }

        internal static string Shown(string line)
        {
            if (line == null) return "(end of file)";
            return line.Trim().Length == 0 ? "(blank line)" : line.Trim();
        }

        private static string Relative(string directory, string file)
        {
            return Path.GetRelativePath(directory, file).Replace('\\', '/');
        }
    }

    /// <summary>One public overload of a generated block, for <c>list</c>.</summary>
    internal sealed class Overload
    {
        private static readonly Regex Header = new Regex(@"^\s*public static (async )?(?<ret>\S.*?) (?<name>[A-Za-z_][A-Za-z0-9_]*)(<[^()]*>)?\((?<parameters>.*)\)$", RegexOptions.Compiled);

        private Overload(string signature, string shape, bool fastPath)
        {
            Signature = signature;
            Shape = shape;
            FastPath = fastPath;
        }

        public string Signature { get; }

        /// <summary>sync source / async source / static, with sync or async delegates (docs/design/02-async-architecture.md, 2.1).</summary>
        public string Shape { get; }

        public bool FastPath { get; }

        /// <summary>The public overloads of every block of <paramref name="template"/> for one backend.</summary>
        public static List<Overload> Scan(Template template, Backend backend)
        {
            var overloads = new List<Overload>();
            for (var b = 0; b < template.BlockCount; b++)
            {
                var lines = template.Expand(b, backend);
                var fastPath = false;
                for (var i = 0; i < lines.Count; i++)
                {
                    if (lines[i] == "#if " + Backend.FastPathCondition) fastPath = true;
                    if (lines[i] == "#endif") fastPath = false;
                    if (!lines[i].TrimStart().StartsWith("public static ", StringComparison.Ordinal)) continue;
                    var signature = lines[i].Trim();
                    while (!signature.EndsWith(')') && i + 1 < lines.Count)
                    {
                        var part = lines[++i].Trim();
                        signature += signature.EndsWith('(') ? part : " " + part;
                    }

                    var match = Header.Match(signature);
                    if (!match.Success) throw new TemplateException(template.Name, 0, "cannot read the signature '" + signature + "'");
                    if (fastPath && !match.Groups[1].Success)
                    {
                        // The entry of a fast path; the #else signature after it is the same overload.
                        overloads.Add(new Overload(Compact(match), ShapeOf(match, backend), true));
                        continue;
                    }

                    if (fastPath) continue;
                    overloads.Add(new Overload(Compact(match), ShapeOf(match, backend), false));
                }
            }

            return overloads;
        }

        private static string Compact(Match match)
        {
            return match.Groups["name"].Value + "(" + match.Groups["parameters"].Value + ")";
        }

        private static string ShapeOf(Match match, Backend backend)
        {
            var parameters = Split(match.Groups["parameters"].Value);
            var task = new Regex(@"\b" + backend.TaskType + @"\b");
            var source = "static";
            if (parameters.Count > 0 && parameters[0].StartsWith("this ", StringComparison.Ordinal))
            {
                source = task.IsMatch(parameters[0]) ? "async source" : "sync source";
                parameters.RemoveAt(0);
            }

            var rest = "sync arguments";
            if (parameters.Exists(p => p.StartsWith("Func<", StringComparison.Ordinal) && task.IsMatch(p))) rest = "async delegate";
            else if (parameters.Exists(p => task.IsMatch(p))) rest = "async input";
            return source + ", " + rest;
        }

        private static List<string> Split(string parameters)
        {
            var result = new List<string>();
            var depth = 0;
            var start = 0;
            for (var i = 0; i < parameters.Length; i++)
            {
                var c = parameters[i];
                if (c == '<' || c == '(' || c == '[') depth++;
                else if (c == '>' || c == ')' || c == ']') depth--;
                else if (c == ',' && depth == 0)
                {
                    result.Add(parameters.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }

            if (parameters.Trim().Length > 0) result.Add(parameters.Substring(start).Trim());
            return result;
        }
    }
}
