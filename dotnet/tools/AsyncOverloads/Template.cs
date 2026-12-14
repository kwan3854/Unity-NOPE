using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// The description of one operation: the async overloads of one runtime file, each written once for both backends
    /// (README.md, "Template syntax"). A template is a list of named <c>@block</c> sections; each becomes the pair of
    /// generated blocks of its runtime file whose markers end with its name (<c>#Map</c>), wherever that pair stands in the
    /// file (#273). The <c>using</c> pair at the top names no block.
    /// </summary>
    internal sealed class Template
    {
        private static readonly Regex Token = new Regex(@"\$(?<name>[A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);

        /// <summary>The line of the <c>@condition</c> directive: the keyword, then what follows it.</summary>
        private static readonly Regex ConditionDirective = new Regex(@"^@condition(?![A-Za-z0-9_])(?<value>.*)$", RegexOptions.Compiled);

        /// <summary>The one symbol a <c>@condition</c> may name.</summary>
        private static readonly Regex Symbol = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

        /// <summary>The line of the <c>@block</c> directive: the keyword, then the block's name (#273).</summary>
        private static readonly Regex BlockDirective = new Regex(@"^@block(?![A-Za-z0-9_])(?<value>.*)$", RegexOptions.Compiled);

        /// <summary>The name of a block, which the markers of its pair end with after a '#' (#273).</summary>
        public static readonly Regex BlockName = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

        /// <summary>
        /// A name that starts with a backend's task type (<c>UniTask</c>, <c>UniTaskStatus</c>, <c>AwaitableCompletionSource</c>):
        /// on a line both backends share, it would reach the other backend's block.
        /// </summary>
        private static readonly Regex BackendName = new Regex(
            @"(?<![\w$])(" + string.Join("|", Backend.All.Select(b => Regex.Escape(b.TaskType))) + @")\w*",
            RegexOptions.Compiled);

        private readonly List<List<Node>> _blocks;

        private readonly List<string> _names;

        private Template(string name, List<List<Node>> blocks, List<string> names, string condition)
        {
            Name = name;
            _blocks = blocks;
            _names = names;
            Condition = condition;
        }

        /// <summary>The template's path in messages (relative to the repository root).</summary>
        public string Name { get; }

        /// <summary>
        /// The symbol of the template's <c>@condition</c> (#206), which every generated <c>#if</c> of its file needs besides
        /// the backend's, such as <c>NOPE_WEBREQUEST_SUPPORT</c>; null without the directive.
        /// </summary>
        public string Condition { get; }

        /// <summary>The number of <c>@block</c> sections.</summary>
        public int BlockCount => _blocks.Count;

        /// <summary>The names of the <c>@block</c> sections, in the template's order (#273).</summary>
        public IReadOnlyList<string> BlockNames => _names;

        /// <summary>The index of the block named <paramref name="blockName"/>, or -1.</summary>
        public int IndexOf(string blockName) => _names.IndexOf(blockName);

        /// <summary>The number of overloads that get #82's fast path in the UniTask block.</summary>
        public int FastPathCount
        {
            get
            {
                var count = 0;
                foreach (var block in _blocks)
                {
                    foreach (var node in block)
                    {
                        if (node.Kind == NodeKind.FastPath) count++;
                    }
                }

                return count;
            }
        }

        /// <summary>
        /// Of <see cref="FastPathCount"/>, the overloads that are entries of a shared core (#238): methods that are not
        /// <c>async</c>, with the fast path inside their body and no core of their own.
        /// </summary>
        public int SharedCoreEntryCount
        {
            get
            {
                var count = 0;
                foreach (var block in _blocks)
                {
                    for (var i = 0; i < block.Count; i++)
                    {
                        if (block[i].Kind == NodeKind.FastPath && FastPath.IsSharedCoreEntry(block, i + 1)) count++;
                    }
                }

                return count;
            }
        }

        /// <summary>
        /// The condition of the generated <c>#if</c>s of <paramref name="backend"/> in the template's file: the backend's
        /// condition, after the template's <see cref="Condition"/> when it has one (<see cref="Backend.Within"/>).
        /// </summary>
        public string ConditionOf(Backend backend)
        {
            return Condition == null ? backend.Condition : backend.Within(Condition);
        }

        /// <summary>Reads a template. Throws <see cref="TemplateException"/> with the line of the first problem.</summary>
        public static Template Parse(string text, string name)
        {
            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var count = lines.Length;
            if (count > 0 && lines[count - 1].Length == 0) count--; // the newline at the end of the file

            var blocks = new List<List<Node>>();
            var names = new List<string>();
            var nameLines = new Dictionary<string, int>(StringComparer.Ordinal);
            List<Node> block = null;
            Section section = Section.None;
            var sectionLine = 0;
            FastPathNode fastPath = null; // a @fastpath whose signature has not started yet
            List<string> sub = null; // the lines of an open @comment or @entry
            string subName = null;
            var blockLine = 0;
            string condition = null;
            var conditionLine = 0;
            for (var i = 0; i < count; i++)
            {
                var line = lines[i];
                var number = i + 1;
                if (sub != null)
                {
                    if (line.TrimEnd() == "@end")
                    {
                        if (sub.TrueForAll(l => l.Trim().Length == 0)) throw new TemplateException(name, number, subName + " is empty: remove it, or write its lines");
                        sub = null;
                        subName = null;
                    }
                    else if (line.StartsWith('@'))
                    {
                        throw new TemplateException(name, number, "'" + line + "' inside " + subName + "; close it with @end first");
                    }
                    else
                    {
                        CheckTokens(line, name, number);
                        sub.Add(line);
                    }

                    continue;
                }

                if (line.StartsWith("@//", StringComparison.Ordinal)) continue;

                var conditionDirective = ConditionDirective.Match(line.TrimEnd());
                if (conditionDirective.Success)
                {
                    if (condition != null) throw new TemplateException(name, number, "@condition twice (the first on line " + conditionLine + ")");
                    if (block != null) throw new TemplateException(name, number, "@condition after the first @block: it applies to every generated #if of the file, so it comes before the first @block");
                    condition = ReadCondition(conditionDirective.Groups["value"].Value.Trim(), name, number);
                    conditionLine = number;
                    continue;
                }

                var blockDirective = BlockDirective.Match(line.TrimEnd());
                if (blockDirective.Success)
                {
                    if (section != Section.None) throw new TemplateException(name, number, "@block inside " + Describe(section) + " (opened on line " + sectionLine + ")");
                    if (fastPath != null) throw new TemplateException(name, number, "@block after the @fastpath of line " + fastPath.Line + ", before its method");
                    var blockName = ReadBlockName(blockDirective.Groups["value"].Value.Trim(), name, number);
                    if (nameLines.TryGetValue(blockName, out var first))
                    {
                        throw new TemplateException(name, number, "@block " + blockName + " twice (the first on line " + first + "): each block has a name of its own, which the markers of its pair end with");
                    }

                    CheckNotEmpty(block, name, blockLine);
                    block = new List<Node>();
                    blockLine = number;
                    blocks.Add(block);
                    names.Add(blockName);
                    nameLines[blockName] = number;
                    continue;
                }

                if (line.StartsWith('@'))
                {
                    var directive = line.TrimEnd();
                    switch (directive)
                    {
                        case "@uniTask":
                        case "@awaitable":
                        case "@fastpathOnly":
                            if (block == null) throw new TemplateException(name, number, directive + " before the first @block");
                            if (section != Section.None) throw new TemplateException(name, number, directive + " inside " + Describe(section) + " (opened on line " + sectionLine + "); sections do not nest");
                            if (fastPath != null) throw new TemplateException(name, number, directive + " after the @fastpath of line " + fastPath.Line + ", before its method");
                            section = directive == "@uniTask" ? Section.UniTask : directive == "@awaitable" ? Section.Awaitable : Section.FastPathOnly;
                            sectionLine = number;
                            if (section == Section.FastPathOnly) block.Add(new Node(NodeKind.FastPathOnlyStart, null, number, Backend.UniTask));
                            break;
                        case "@end":
                            if (section == Section.None) throw new TemplateException(name, number, "@end without @uniTask, @awaitable, @fastpathOnly, @comment or @entry");
                            if (fastPath != null) throw new TemplateException(name, number, "@end after the @fastpath of line " + fastPath.Line + ", before its method: the method must be in the same section");
                            if (section == Section.FastPathOnly) block.Add(new Node(NodeKind.FastPathOnlyEnd, null, number, Backend.UniTask));
                            section = Section.None;
                            break;
                        case "@fastpath":
                            if (block == null) throw new TemplateException(name, number, "@fastpath before the first @block");
                            if (section == Section.Awaitable || section == Section.FastPathOnly)
                            {
                                throw new TemplateException(name, number, "@fastpath inside " + Describe(section) + ": the fast path exists in the UniTask block only, and not inside @fastpathOnly");
                            }

                            if (fastPath != null) throw new TemplateException(name, number, "@fastpath after the @fastpath of line " + fastPath.Line + ", before its method");
                            fastPath = new FastPathNode(number);
                            block.Add(fastPath);
                            break;
                        case "@comment":
                        case "@entry":
                            if (fastPath == null) throw new TemplateException(name, number, directive + " must follow @fastpath, before the method's signature");
                            if (directive == "@comment")
                            {
                                if (fastPath.Comment != null || fastPath.Entry != null) throw new TemplateException(name, number, "@comment twice, or after @entry");
                                fastPath.Comment = sub = new List<string>();
                            }
                            else
                            {
                                if (fastPath.Entry != null) throw new TemplateException(name, number, "@entry twice");
                                fastPath.Entry = sub = new List<string>();
                            }

                            subName = directive + " (line " + number + ")";
                            break;
                        default:
                            throw new TemplateException(name, number, "unknown directive '" + directive + "' (README.md, \"Template syntax\")");
                    }

                    continue;
                }

                if (block == null)
                {
                    if (line.Trim().Length == 0) continue;
                    throw new TemplateException(name, number, "text before the first @block");
                }

                CheckTokens(line, name, number);
                var only = section == Section.UniTask || section == Section.FastPathOnly ? Backend.UniTask : section == Section.Awaitable ? Backend.Awaitable : null;
                var backendName = only == null ? BackendName.Match(line) : Match.Empty;
                if (backendName.Success)
                {
                    throw new TemplateException(
                        name,
                        number,
                        "'" + backendName.Value + "' on a line both backends share: it names one backend. Write $Task for the task type, or put the line in @uniTask / @awaitable");
                }

                block.Add(new Node(NodeKind.Text, line, number, only));
                fastPath = null;
            }

            if (sub != null) throw new TemplateException(name, count, subName + " is not closed with @end");
            if (section != Section.None) throw new TemplateException(name, count, Describe(section) + " of line " + sectionLine + " is not closed with @end");
            if (fastPath != null) throw new TemplateException(name, fastPath.Line, "@fastpath without a method after it");
            if (blocks.Count == 0) throw new TemplateException(name, 1, "no @block");
            CheckNotEmpty(block, name, blockLine);
            return new Template(name, blocks, names, condition);
        }

        /// <summary>The lines of the k-th block of <paramref name="backend"/>, between its <c>#if</c> and its <c>#endif</c>.</summary>
        public List<string> Expand(int index, Backend backend)
        {
            var output = new List<string>();
            var nodes = _blocks[index];
            for (var i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                if (node.Only != null && node.Only != backend) continue;
                switch (node.Kind)
                {
                    case NodeKind.FastPathOnlyStart:
                        output.Add("#if " + Backend.FastPathCondition);
                        break;
                    case NodeKind.FastPathOnlyEnd:
                        output.Add("#endif");
                        break;
                    case NodeKind.FastPath:
                        if (backend != Backend.UniTask) break;
                        i = FastPath.Emit(this, (FastPathNode)node, nodes, i + 1, output);
                        break;
                    default:
                        output.Add(Substitute(node.Text, backend));
                        break;
                }
            }

            return output;
        }

        /// <summary>Replaces the tokens of one line for one backend.</summary>
        internal static string Substitute(string line, Backend backend)
        {
            return Token.Replace(line, m => m.Groups["name"].Value == "Task" ? backend.TaskType : backend.Suffix);
        }

        /// <summary>
        /// The symbol of a <c>@condition</c>: one symbol, and not one that a backend's condition reads. The backend's
        /// condition is added to every generated <c>#if</c> anyway, and a backend symbol here would select a backend
        /// outside <see cref="Backend"/>.
        /// </summary>
        private static string ReadCondition(string value, string name, int number)
        {
            if (!Symbol.IsMatch(value) || value == "true" || value == "false")
            {
                throw new TemplateException(name, number, "@condition takes one symbol, such as '@condition NOPE_WEBREQUEST_SUPPORT'; found '" + value + "'");
            }

            if (Backend.AllSymbols.Contains(value))
            {
                throw new TemplateException(name, number, "@condition names the backend symbol " + value + ": every generated #if already has its backend's condition (Backend.cs). @condition is for the other condition the file needs, such as a module's");
            }

            return value;
        }

        /// <summary>
        /// The name of a <c>@block</c> (#273): one identifier, which the markers of the block's pair in the runtime file end
        /// with after a '#', so that <c>check</c> matches the pair by name wherever it stands in the file.
        /// </summary>
        private static string ReadBlockName(string value, string name, int number)
        {
            if (!BlockName.IsMatch(value))
            {
                throw new TemplateException(name, number, "@block takes one name, such as '@block Map', which the markers of its pair in the runtime file end with ('#Map');"
                    + " found '" + value + "'");
            }

            return value;
        }

        private static void CheckTokens(string line, string name, int number)
        {
            foreach (Match m in Token.Matches(line))
            {
                var token = m.Groups["name"].Value;
                if (token != "Task" && token != "Async")
                {
                    throw new TemplateException(name, number, "unknown token '$" + token + "': the tokens are $Task and $Async, and a token ends where an identifier would (write $Task<, not $TaskStatus)");
                }
            }
        }

        private static void CheckNotEmpty(List<Node> block, string name, int line)
        {
            if (block != null && !block.Exists(n => n.Kind != NodeKind.Text || n.Text.Trim().Length != 0))
            {
                throw new TemplateException(name, line, "@block without lines: its pair of generated blocks would be empty");
            }
        }

        private static string Describe(Section section)
        {
            return section == Section.UniTask ? "@uniTask" : section == Section.Awaitable ? "@awaitable" : "@fastpathOnly";
        }

        private enum Section
        {
            None,
            UniTask,
            Awaitable,
            FastPathOnly,
        }

        internal enum NodeKind
        {
            Text,
            FastPath,
            FastPathOnlyStart,
            FastPathOnlyEnd,
        }

        internal class Node
        {
            public Node(NodeKind kind, string text, int line, Backend only)
            {
                Kind = kind;
                Text = text;
                Line = line;
                Only = only;
            }

            public NodeKind Kind { get; }

            /// <summary>The template text of a <see cref="NodeKind.Text"/> line.</summary>
            public string Text { get; }

            /// <summary>The line in the template.</summary>
            public int Line { get; }

            /// <summary>The one backend this node is for, or null for both.</summary>
            public Backend Only { get; }
        }

        internal sealed class FastPathNode : Node
        {
            public FastPathNode(int line)
                : base(NodeKind.FastPath, null, line, Backend.UniTask)
            {
            }

            /// <summary>The comment at the top of the entry (<c>@comment</c>), or null for the default one.</summary>
            public List<string> Comment { get; set; }

            /// <summary>What the entry does with a receiver that succeeded (<c>@entry</c>), or null for the default.</summary>
            public List<string> Entry { get; set; }
        }
    }

    /// <summary>A template that cannot be read or expanded; the message names the template and the line.</summary>
    internal sealed class TemplateException : Exception
    {
        public TemplateException(string template, int line, string message)
            : base(template + "(" + line + "): " + message)
        {
        }
    }
}
