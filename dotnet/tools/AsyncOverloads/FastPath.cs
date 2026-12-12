using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// The UniTask shape of an overload marked <c>@fastpath</c>: #82's synchronous fast path, in the form #101's hook
    /// fixes (docs/design/02-async-architecture.md, A-1, "For #101's generator"):
    /// <list type="bullet">
    /// <item>the doc comment stays before the <c>#if</c> (the template writes it before <c>@fastpath</c>);</item>
    /// <item>inside <c>#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH</c>, the public non-<c>async</c> entry, the
    /// only method with <c>this</c>: the <c>try</c> reads the status and computes the outcome, its <c>catch</c> returns
    /// <c>UniTask.FromException</c>, a receiver that has not succeeded goes to the core, and the completed task is built
    /// after the <c>try</c>; then the signature of the private <c>async</c> core, <c>&lt;Name&gt;Core</c>, which takes the
    /// receiver as its first parameter;</item>
    /// <item><c>#else</c>, the public <c>async</c> signature and nothing else (BuildRegions refuses code there);</item>
    /// <item><c>#endif</c>, and the one body both signatures share.</item>
    /// </list>
    /// The entry computes the outcome with the synchronous operator of the same name, unless the template gives its own
    /// lines (<c>@entry</c>: an async binder, the async callback of MapSafe and BindSafe), or forwards the receiver's value
    /// (<c>@forward</c>, #105: an asynchronous callback): it then returns the task of the overload of the same name with
    /// a plain receiver, an <c>async</c> method that awaits the callback's task as the core would, after the <c>try</c>.
    /// The Awaitable block gets the plain <c>async</c> method, which is also what the <c>#else</c> branch compiles.
    /// </summary>
    internal static class FastPath
    {
        /// <summary>The comment of an entry whose template gives none.</summary>
        public const string DefaultComment = "// #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.";

        /// <summary>The comment of an entry marked <c>@forward</c> whose template gives none.</summary>
        public const string ForwardComment = "// #82's fast path, forwarded (#105): see Map(UniTask<Result>, state, asyncSelector) in ResultExtensions.Map.cs.";

        private static readonly Regex Header = new Regex(
            @"^(?<indent>\s*)public static async (?<ret>\S.*) (?<name>[A-Za-z_][A-Za-z0-9_]*)(?<generics><[^()]*>)?\($",
            RegexOptions.Compiled);

        private static readonly Regex Parameter = new Regex(
            @"^(?<this>this )?(?<type>\S.*) (?<name>[A-Za-z_][A-Za-z0-9_]*)(?<end>[,)])$",
            RegexOptions.Compiled);

        /// <summary>
        /// Emits the overload whose signature starts at <paramref name="start"/> into <paramref name="output"/> and returns
        /// the index of the last node it consumed (the opening brace of the body, which it also emits).
        /// </summary>
        public static int Emit(Template template, Template.FastPathNode node, List<Template.Node> nodes, int start, List<string> output)
        {
            var backend = Backend.UniTask;
            var signature = new List<string>();
            var brace = -1;
            for (var i = start; i < nodes.Count; i++)
            {
                var next = nodes[i];
                if (next.Only != null && next.Only != backend) continue;
                if (next.Kind != Template.NodeKind.Text) break;
                if (next.Text.Trim() == "{")
                {
                    brace = i;
                    break;
                }

                signature.Add(Template.Substitute(next.Text, backend));
            }

            if (brace < 0 || signature.Count < 2)
            {
                throw Refused(template, node, "it must be followed by a method whose signature spans several lines (one parameter per line) and whose body opens with '{' on a line of its own");
            }

            var constraint = signature.Find(l => l.TrimStart().StartsWith("where ", StringComparison.Ordinal));
            if (constraint != null)
            {
                throw Refused(template, node, "a type constraint is not supported with @fastpath: the entry, the core and the #else signature would each need it,"
                    + " and FastPath.cs does not copy it yet; found '" + constraint.Trim() + "'");
            }

            var header = Header.Match(signature[0]);
            if (!header.Success)
            {
                throw Refused(template, node, "the signature must start with 'public static async $Task<T> Name<...>(' on one line; found '" + signature[0].Trim() + "'");
            }

            var indent = header.Groups["indent"].Value;
            var ret = header.Groups["ret"].Value;
            var name = header.Groups["name"].Value;
            var generics = header.Groups["generics"].Value;
            var taskPrefix = backend.TaskType + "<";
            if (!IsTask(ret, taskPrefix))
            {
                throw Refused(template, node, "the method must return $Task<T>; it returns '" + ret + "'");
            }

            var result = ret.Substring(taskPrefix.Length, ret.Length - taskPrefix.Length - 1);
            var names = new List<string>();
            for (var p = 1; p < signature.Count; p++)
            {
                var parameter = Parameter.Match(signature[p].Trim());
                var last = p == signature.Count - 1;
                if (!parameter.Success || parameter.Groups["end"].Value != (last ? ")" : ",") || TopLevelCommas(parameter.Groups["type"].Value) > 0 || parameter.Groups["type"].Value.Contains('='))
                {
                    throw Refused(template, node, "one parameter per line, without a default value, each ending with ',' and the last with ')'; found '" + signature[p].Trim() + "'");
                }

                var isThis = parameter.Groups["this"].Success;
                if (p == 1 && (!isThis || !IsTask(parameter.Groups["type"].Value, taskPrefix)))
                {
                    throw Refused(template, node, "#82's fast path applies only to an async-source extension method, whose first parameter is 'this $Task<...>'; found '" + signature[p].Trim() + "'");
                }

                if (p > 1 && isThis) throw Refused(template, node, "'this' on a parameter other than the first");
                names.Add(parameter.Groups["name"].Value);
            }

            var receiver = names[0];
            var arguments = string.Join(", ", names.GetRange(1, names.Count - 1));
            var i1 = indent + "    ";
            var i2 = i1 + "    ";
            var i3 = i2 + "    ";

            // @forward: the local that holds the receiver's value, of the receiver's type argument.
            string received = null;
            if (node.Forward)
            {
                var receiverType = Parameter.Match(signature[1].Trim()).Groups["type"].Value;
                received = receiverType.Substring(taskPrefix.Length, receiverType.Length - taskPrefix.Length - 1);
                foreach (var local in new[] { "completed", "received", "ex" })
                {
                    if (names.Contains(local)) throw Refused(template, node, "@forward declares a local '" + local + "' in the entry: rename the parameter of that name");
                }
            }

            output.Add("#if " + Backend.FastPathCondition);
            output.Add(indent + "public static " + ret + " " + name + generics + "(");
            output.AddRange(signature.GetRange(1, signature.Count - 1));
            output.Add(indent + "{");
            if (node.Comment != null)
            {
                foreach (var line in node.Comment) output.Add(Template.Substitute(line, backend));
            }
            else
            {
                output.Add(i1 + (node.Forward ? ForwardComment : DefaultComment));
            }

            output.Add(i1 + "var completed = false;");
            output.Add(i1 + (node.Forward ? received + " received" : result + " outcome") + " = default;");
            output.Add(i1 + "try");
            output.Add(i1 + "{");
            output.Add(i2 + "if (" + receiver + ".Status == UniTaskStatus.Succeeded)");
            output.Add(i2 + "{");
            if (node.Forward)
            {
                output.Add(i3 + "received = " + receiver + ".GetAwaiter().GetResult();");
            }
            else if (node.Entry != null)
            {
                foreach (var line in node.Entry) output.Add(Template.Substitute(line, backend));
            }
            else
            {
                output.Add(i3 + "outcome = " + receiver + ".GetAwaiter().GetResult()." + name + "(" + arguments + ");");
            }

            output.Add(i3 + "completed = true;");
            output.Add(i2 + "}");
            output.Add(i1 + "}");
            output.Add(i1 + "catch (Exception ex)");
            output.Add(i1 + "{");
            output.Add(i2 + "return UniTask.FromException<" + result + ">(ex);");
            output.Add(i1 + "}");
            output.Add(string.Empty);
            output.Add(i1 + "if (!completed) return " + name + "Core(" + receiver + (arguments.Length == 0 ? string.Empty : ", " + arguments) + ");");
            output.Add(i1 + (node.Forward ? "return received." + name + "(" + arguments + ");" : "return new UniTask<" + result + ">(outcome);"));
            output.Add(indent + "}");
            output.Add(string.Empty);
            output.Add(indent + "private static async " + ret + " " + name + "Core" + generics + "(");
            var receiverLine = signature[1];
            var at = receiverLine.IndexOf("this ", StringComparison.Ordinal);
            output.Add(receiverLine.Remove(at, "this ".Length));
            output.AddRange(signature.GetRange(2, signature.Count - 2));
            output.Add("#else");
            output.AddRange(signature);
            output.Add("#endif");
            output.Add(Template.Substitute(nodes[brace].Text, backend));
            return brace;
        }

        /// <summary>
        /// Whether <paramref name="type"/> is one task type, <paramref name="prefix"/> (<c>UniTask&lt;</c>) up to the
        /// <c>&gt;</c> that closes it at the last character: not an array, a nullable or another type around it.
        /// </summary>
        private static bool IsTask(string type, string prefix)
        {
            if (!type.StartsWith(prefix, StringComparison.Ordinal)) return false;
            var depth = 0;
            for (var i = prefix.Length - 1; i < type.Length; i++)
            {
                if (type[i] == '<')
                {
                    depth++;
                }
                else if (type[i] == '>' && --depth == 0)
                {
                    return i == type.Length - 1;
                }
            }

            return false;
        }

        private static int TopLevelCommas(string type)
        {
            var depth = 0;
            var commas = 0;
            foreach (var c in type)
            {
                if (c == '<' || c == '(' || c == '[') depth++;
                else if (c == '>' || c == ')' || c == ']') depth--;
                else if (c == ',' && depth == 0) commas++;
            }

            return commas;
        }

        private static TemplateException Refused(Template template, Template.FastPathNode node, string why)
        {
            return new TemplateException(template.Name, node.Line, "@fastpath: " + why);
        }
    }
}
