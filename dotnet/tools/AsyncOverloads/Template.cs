using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// The description of one operation: the async overloads of one runtime file, each written once for both backends
    /// (README.md, "Template syntax"). A template is a list of <c>@block</c> sections; the k-th section becomes the k-th
    /// pair of generated blocks of its runtime file (the pair after the <c>using</c> pair at the top).
    /// </summary>
    internal sealed class Template
    {
        private static readonly Regex Token = new Regex(@"\$(?<name>[A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);

        /// <summary>
        /// A name that starts with a backend's task type (<c>UniTask</c>, <c>UniTaskStatus</c>, <c>AwaitableCompletionSource</c>):
        /// on a line both backends share, it would reach the other backend's block.
        /// </summary>
        private static readonly Regex BackendName = new Regex(
            @"(?<![\w$])(" + string.Join("|", Backend.All.Select(b => Regex.Escape(b.TaskType))) + @")\w*",
            RegexOptions.Compiled);

        private readonly List<List<Node>> _blocks;

        private Template(string name, List<List<Node>> blocks)
        {
            Name = name;
            _blocks = blocks;
        }

        /// <summary>The template's path in messages (relative to the repository root).</summary>
        public string Name { get; }

        /// <summary>The number of <c>@block</c> sections.</summary>
        public int BlockCount => _blocks.Count;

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

        /// <summary>Reads a template. Throws <see cref="TemplateException"/> with the line of the first problem.</summary>
        public static Template Parse(string text, string name)
        {
            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var count = lines.Length;
            if (count > 0 && lines[count - 1].Length == 0) count--; // the newline at the end of the file

            var blocks = new List<List<Node>>();
            List<Node> block = null;
            Section section = Section.None;
            var sectionLine = 0;
            FastPathNode fastPath = null; // a @fastpath whose signature has not started yet
            List<string> sub = null; // the lines of an open @comment or @entry
            string subName = null;
            var blockLine = 0;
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

                if (line.StartsWith('@'))
                {
                    var directive = line.TrimEnd();
                    switch (directive)
                    {
                        case "@block":
                            if (section != Section.None) throw new TemplateException(name, number, "@block inside " + Describe(section) + " (opened on line " + sectionLine + ")");
                            if (fastPath != null) throw new TemplateException(name, number, "@block after the @fastpath of line " + fastPath.Line + ", before its method");
                            CheckNotEmpty(block, name, blockLine);
                            block = new List<Node>();
                            blockLine = number;
                            blocks.Add(block);
                            break;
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
                                if (fastPath.Comment != null || fastPath.Entry != null || fastPath.Forward) throw new TemplateException(name, number, "@comment twice, or after @entry or @forward");
                                fastPath.Comment = sub = new List<string>();
                            }
                            else
                            {
                                if (fastPath.Entry != null) throw new TemplateException(name, number, "@entry twice");
                                if (fastPath.Forward) throw new TemplateException(name, number, "@entry after @forward: an entry either computes the outcome or forwards the receiver's value, not both");
                                fastPath.Entry = sub = new List<string>();
                            }

                            subName = directive + " (line " + number + ")";
                            break;
                        case "@forward":
                            if (fastPath == null) throw new TemplateException(name, number, "@forward must follow @fastpath, before the method's signature");
                            if (fastPath.Forward) throw new TemplateException(name, number, "@forward twice");
                            if (fastPath.Entry != null) throw new TemplateException(name, number, "@forward after @entry: an entry either computes the outcome or forwards the receiver's value, not both");
                            fastPath.Forward = true;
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
            return new Template(name, blocks);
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

            /// <summary>
            /// <c>@forward</c>: the entry hands the receiver's value to the overload of the same name that takes it as a plain
            /// value, and returns that overload's task (README.md, "The fast path").
            /// </summary>
            public bool Forward { get; set; }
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
