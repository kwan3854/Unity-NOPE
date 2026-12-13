using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// A runtime source file and its generated regions. A generated block is an <c>#if</c> whose line ends with the
    /// marker comment (<see cref="Marker"/>), up to its <c>#endif</c>. Generated blocks come in pairs, UniTask then
    /// Awaitable, separated by one blank line; the first pair holds the backends' <c>using</c> directives and each
    /// further pair the k-th <c>@block</c> of the file's template. Everything outside the generated blocks is
    /// hand-written and is never changed.
    /// </summary>
    internal static class RuntimeFile
    {
        /// <summary>The start of the marker comment; the template's path follows.</summary>
        public const string MarkerPrefix = "// generated from dotnet/tools/AsyncOverloads/Templates/";

        /// <summary>A comment that names the tool: a marker, or a damaged one.</summary>
        private const string ToolName = "dotnet/tools/AsyncOverloads";

        /// <summary>A symbol of a backend's condition (<see cref="Backend.AllSymbols"/>).</summary>
        private static readonly Regex BackendSymbol = new Regex(@"\b(" + string.Join("|", Backend.AllSymbols.Select(Regex.Escape)) + @")\b", RegexOptions.Compiled);

        /// <summary>A '#define' or '#undef' and the symbol it names.</summary>
        private static readonly Regex Definition = new Regex(@"^#\s*(?<keyword>define|undef)(?![A-Za-z0-9_])\s*(?<symbol>[A-Za-z0-9_]*)", RegexOptions.Compiled);

        /// <summary>A line git writes into a file with a merge conflict (at column 0).</summary>
        private static readonly Regex ConflictMarker = new Regex(@"^(<{7}|\|{7}|>{7})( |$)|^={7}$", RegexOptions.Compiled);

        /// <summary>
        /// A conditional directive as C# reads it (on a trimmed line): white space may follow the '#', and the keyword
        /// ends where an identifier would, so '#if(A)', '#if!A' and '#endif// x' are directives too.
        /// </summary>
        private static readonly Regex Directive = new Regex(@"^#\s*(?<keyword>if|elif|endif)(?![A-Za-z0-9_])(?<rest>.*)$", RegexOptions.Compiled);

        /// <summary>The marker comment of the blocks generated from the template at <paramref name="templatePath"/> (relative to Templates/).</summary>
        public static string Marker(string templatePath) => MarkerPrefix + templatePath;

        /// <summary>
        /// Reads the generated blocks and the hand-written backend <c>#if</c>s of a file (text with LF line ends).
        /// <paramref name="templatePath"/> is the template the markers must name, or null for a file without a template.
        /// <paramref name="expectedTemplatePath"/> is the template such a file would have (null outside Runtime/Core/),
        /// and <paramref name="templateUnreadable"/> says that it exists but could not be read, which is reported on its own.
        /// </summary>
        public static Layout Read(string text, string name, string templatePath, string expectedTemplatePath = null, bool templateUnreadable = false)
        {
            var lines = text.Split('\n');
            var layout = new Layout(lines);
            var stack = new Stack<bool>(); // one entry per open #if: whether it opens a generated block
            var blockStart = -1;
            for (var i = 0; i < lines.Length; i++)
            {
                var definition = Definition.Match(lines[i].Trim());
                if (definition.Success && Backend.AllSymbols.Contains(definition.Groups["symbol"].Value))
                {
                    layout.Problems.Add(At(name, i, "a '#" + definition.Groups["keyword"].Value + " " + definition.Groups["symbol"].Value
                        + "': the backends are selected by the asmdef and the project's defines, never by a runtime file"));
                    continue;
                }

                var directive = Directive.Match(lines[i].Trim());
                if (!directive.Success) continue;
                var keyword = directive.Groups["keyword"].Value;
                if (keyword != "endif")
                {
                    var isIf = keyword == "if";
                    var rest = directive.Groups["rest"].Value;
                    var comment = rest.IndexOf("//", StringComparison.Ordinal);
                    var condition = (comment < 0 ? rest : rest.Substring(0, comment)).Trim();
                    var trailing = comment < 0 ? string.Empty : rest.Substring(comment).Trim();
                    var inGenerated = stack.Contains(true);
                    if (trailing.Contains(ToolName, StringComparison.Ordinal))
                    {
                        if (!isIf || !trailing.StartsWith(MarkerPrefix, StringComparison.Ordinal))
                        {
                            layout.Problems.Add(At(name, i, "a damaged marker '" + trailing + "'; a generated block opens with '#if <condition> " + MarkerPrefix + "<template>'"));
                        }
                        else if (inGenerated || stack.Count > 0)
                        {
                            layout.Problems.Add(At(name, i, "a marker inside another #if: a generated block is never nested (a marker was duplicated or moved)"));
                        }
                        else if (templatePath == null)
                        {
                            // A template that exists but could not be read is reported with its own line, not here.
                            if (!templateUnreadable)
                            {
                                layout.Problems.Add(At(
                                    name,
                                    i,
                                    expectedTemplatePath == null
                                        ? "a generated block outside Runtime/Core/, where no file has a template: remove the marker"
                                        : "a generated block in a file without a template: add Templates/" + expectedTemplatePath + ", or remove the marker"));
                            }
                        }
                        else if (trailing.Substring(MarkerPrefix.Length) != templatePath)
                        {
                            layout.Problems.Add(At(name, i, "the marker names Templates/" + trailing.Substring(MarkerPrefix.Length) + "; this file's template is Templates/" + templatePath));
                        }

                        if (isIf)
                        {
                            stack.Push(stack.Count == 0);
                            if (stack.Count == 1) blockStart = i;
                        }

                        continue;
                    }

                    if (BackendSymbol.IsMatch(condition))
                    {
                        if (!inGenerated)
                        {
                            layout.HandWritten.Add(new HandWrittenIf(i + 1, keyword, condition));
                        }
                        else
                        {
                            layout.Problems.Add(At(name, i, "an #if that names a backend inside a generated block: the block's own #if selects the backend (use @uniTask / @awaitable in the template)"));
                        }
                    }

                    if (isIf) stack.Push(false);
                }
                else
                {
                    if (stack.Count == 0)
                    {
                        layout.Problems.Add(At(name, i, "an #endif without #if"));
                        continue;
                    }

                    if (stack.Pop() && stack.Count == 0)
                    {
                        layout.Blocks.Add(new Range(blockStart, i));
                        blockStart = -1;
                    }
                }
            }

            if (stack.Count > 0) layout.Problems.Add(At(name, lines.Length - 1, "an #if without #endif"));

            for (var b = 0; b < layout.Blocks.Count; b += 2)
            {
                var first = layout.Blocks[b];
                if (b + 1 == layout.Blocks.Count)
                {
                    layout.Problems.Add(At(name, first.Start, "a generated block without its pair: generated blocks come in pairs, UniTask then Awaitable, separated by one blank line (a marker was removed or duplicated)"));
                    break;
                }

                var second = layout.Blocks[b + 1];
                if (second.Start != first.End + 2 || lines[first.End + 1].Trim().Length != 0)
                {
                    layout.Problems.Add(At(name, first.End + 1, "the generated block of line " + (first.Start + 1) + " and the one of line " + (second.Start + 1) + " are not a pair: a pair is UniTask then Awaitable, separated by one blank line (a marker was removed, duplicated or moved)"));
                }

                layout.Pairs.Add(new Range(first.Start, second.End));
            }

            return layout;
        }

        /// <summary>
        /// The file as the template generates it, with LF line ends. Throws <see cref="TemplateException"/> when the
        /// template cannot be expanded; problems of the file itself are in <paramref name="layout"/>. Each block opens
        /// with <see cref="Template.ConditionOf"/> its backend. <paramref name="backends"/> replaces
        /// <see cref="Backend.All"/> (tests).
        /// </summary>
        public static string Generate(Layout layout, Template template, string templatePath, string name, List<string> problems, IReadOnlyList<Backend> backends = null)
        {
            backends ??= Backend.All;
            if (layout.Pairs.Count != template.BlockCount + 1)
            {
                problems.Add(name + ": " + layout.Pairs.Count + " pair(s) of generated blocks, but " + template.Name + " has " + template.BlockCount
                    + " @block(s) plus the using pair: the template no longer matches the file's layout (add or remove a @block, or the marked #if blocks in the file)");
                return null;
            }

            var marker = Marker(templatePath);
            var output = new StringBuilder();
            var next = 0;
            for (var p = 0; p < layout.Pairs.Count; p++)
            {
                var pair = layout.Pairs[p];
                for (var i = next; i < pair.Start; i++) output.Append(layout.Lines[i]).Append('\n');
                for (var b = 0; b < backends.Count; b++)
                {
                    var backend = backends[b];
                    if (b > 0) output.Append('\n');
                    output.Append("#if ").Append(template.ConditionOf(backend)).Append(' ').Append(marker).Append('\n');
                    var body = p == 0 ? new List<string> { "using " + backend.UsingNamespace + ";" } : template.Expand(p - 1, backend);
                    foreach (var line in body) output.Append(line).Append('\n');
                    output.Append("#endif");
                    if (b < backends.Count - 1) output.Append('\n');
                }

                next = pair.End;
                if (next < layout.Lines.Length - 1) output.Append('\n');
                next++;
            }

            for (var i = next; i < layout.Lines.Length; i++)
            {
                output.Append(layout.Lines[i]);
                if (i < layout.Lines.Length - 1) output.Append('\n');
            }

            return output.ToString();
        }

        /// <summary>
        /// The first merge conflict marker (a line git writes at column 0: '&lt;&lt;&lt;&lt;&lt;&lt;&lt; ', '|||||||', '=======',
        /// '&gt;&gt;&gt;&gt;&gt;&gt;&gt; ') inside a generated block, and the first one outside: -1 for none. When the
        /// layout could not be read, every marker counts as outside.
        /// </summary>
        public static (int InBlock, int Outside) ConflictMarkers(Layout layout)
        {
            var inBlock = -1;
            var outside = -1;
            for (var i = 0; i < layout.Lines.Length; i++)
            {
                if (!ConflictMarker.IsMatch(layout.Lines[i])) continue;
                var isInBlock = layout.Problems.Count == 0 && layout.Blocks.Any(b => b.Start < i && i < b.End);
                if (isInBlock && inBlock < 0) inBlock = i;
                if (!isInBlock && outside < 0) outside = i;
            }

            return (inBlock, outside);
        }

        /// <summary>The template of a runtime file: its path relative to Runtime/Core/, with .template for .cs.</summary>
        public static string TemplatePathOf(string coreRelativePath)
        {
            return coreRelativePath.Substring(0, coreRelativePath.Length - ".cs".Length) + ".template";
        }

        private static string At(string name, int index, string message) => name + "(" + (index + 1) + "): " + message;

        /// <summary>Lines (0-based, inclusive) of one generated block or pair.</summary>
        internal readonly struct Range
        {
            public Range(int start, int end)
            {
                Start = start;
                End = end;
            }

            public int Start { get; }

            public int End { get; }
        }

        /// <summary>A hand-written <c>#if</c> or <c>#elif</c> whose condition names a backend.</summary>
        internal readonly struct HandWrittenIf
        {
            public HandWrittenIf(int line, string keyword, string condition)
            {
                Line = line;
                Keyword = keyword;
                Condition = condition;
            }

            public int Line { get; }

            /// <summary>'if' or 'elif'.</summary>
            public string Keyword { get; }

            public string Condition { get; }
        }

        internal sealed class Layout
        {
            public Layout(string[] lines)
            {
                Lines = lines;
            }

            public string[] Lines { get; }

            /// <summary>Every generated block, in order.</summary>
            public List<Range> Blocks { get; } = new List<Range>();

            /// <summary>The generated pairs, from the UniTask block's #if to the Awaitable block's #endif.</summary>
            public List<Range> Pairs { get; } = new List<Range>();

            public List<HandWrittenIf> HandWritten { get; } = new List<HandWrittenIf>();

            public List<string> Problems { get; } = new List<string>();
        }
    }
}
