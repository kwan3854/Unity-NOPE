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
    /// after the <c>try</c>, and the entry calls the core with its type arguments named; then the signature of the private
    /// <c>async</c> core, <c>&lt;Name&gt;Core</c>, which takes the receiver as its first parameter;</item>
    /// <item><c>#else</c>, the public <c>async</c> signature and nothing else (BuildRegions refuses code there);</item>
    /// <item><c>#endif</c>, and the one body both signatures share.</item>
    /// </list>
    /// The entry computes the outcome with the synchronous operator of the same name, unless the template gives its own
    /// lines (<c>@entry</c>: an async binder, the async callback of MapSafe and BindSafe). The Awaitable block gets the
    /// plain <c>async</c> method, which is also what the <c>#else</c> branch compiles.
    /// <para>
    /// A method that is not <c>async</c> is an entry of a shared core (#238: AsyncCore.template): its body hands the
    /// receiver to a core's one state machine. It gets the fast path inside its own body, as an <c>#if</c> without
    /// <c>#else</c> before the template's lines: the same <c>try</c>, and a receiver that has not succeeded goes on to
    /// those lines. No core of its own and no second signature are emitted.
    /// </para>
    /// </summary>
    internal static class FastPath
    {
        /// <summary>How the body of an entry of a shared core starts, in a template (#238).</summary>
        public const string SharedCoreCall = "return AsyncCore$Task.";

        /// <summary>The comment of an entry whose template gives none.</summary>
        public const string DefaultComment = "// #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.";

        private static readonly Regex TypeParameter = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

        private static readonly Regex Header = new Regex(
            @"^(?<indent>\s*)public static (?<async>async )?(?<ret>\S.*) (?<name>[A-Za-z_][A-Za-z0-9_]*)(?<generics><[^()]*>)?\($",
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
                throw Refused(template, node, "the signature must start with 'public static async $Task<T> Name<...>(' on one line ('async' left out for an entry of a shared core); found '" + signature[0].Trim() + "'");
            }

            var inline = !header.Groups["async"].Success;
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

            if (inline)
            {
                // The entry of a shared core: the method as the template writes it, and the fast path as the first lines of
                // its body. A receiver that has not succeeded falls through to the template's lines after the #endif.
                if (!HandsToSharedCore(nodes, brace + 1, backend))
                {
                    throw Refused(template, node, "a method that is not 'async' is an entry of a shared core, whose body starts with '" + SharedCoreCall
                        + "'; make the method 'public static async', or hand its receiver to a core (AsyncCore.template)");
                }

                output.AddRange(signature);
                output.Add(Template.Substitute(nodes[brace].Text, backend));
                output.Add("#if " + Backend.FastPathCondition);
                EmitAttempt(node, backend, output, i1, result, receiver, name, arguments);
                output.Add(string.Empty);
                output.Add(i1 + "if (completed) return new UniTask<" + result + ">(outcome);");
                output.Add("#endif");
                return brace;
            }

            output.Add("#if " + Backend.FastPathCondition);
            output.Add(indent + "public static " + ret + " " + name + generics + "(");
            output.AddRange(signature.GetRange(1, signature.Count - 1));
            output.Add(indent + "{");
            EmitAttempt(node, backend, output, i1, result, receiver, name, arguments);
            output.Add(string.Empty);
            // The call names the core's type arguments (#272): inferring them fails for a type parameter that only the return
            // type uses (CS0411), and next to a core of lower arity with the same parameters it would bind to that one.
            output.Add(i1 + "if (!completed) return " + name + "Core" + generics + "(" + receiver + (arguments.Length == 0 ? string.Empty : ", " + arguments) + ");");
            output.Add(i1 + "return new UniTask<" + result + ">(outcome);");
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
        /// Whether the signature that starts at <paramref name="start"/> is not <c>async</c>: an entry of a shared core
        /// (#238), which gets the fast path inside its body and no core of its own.
        /// </summary>
        public static bool IsSharedCoreEntry(List<Template.Node> nodes, int start)
        {
            for (var i = start; i < nodes.Count; i++)
            {
                var next = nodes[i];
                if (next.Only != null && next.Only != Backend.UniTask) continue;
                if (next.Kind != Template.NodeKind.Text) return false;
                var header = Header.Match(Template.Substitute(next.Text, Backend.UniTask));
                return header.Success && !header.Groups["async"].Success;
            }

            return false;
        }

        private static bool HandsToSharedCore(List<Template.Node> nodes, int start, Backend backend)
        {
            for (var i = start; i < nodes.Count; i++)
            {
                var next = nodes[i];
                if (next.Only != null && next.Only != backend) continue;
                return next.Kind == Template.NodeKind.Text && next.Text.TrimStart().StartsWith(SharedCoreCall, StringComparison.Ordinal);
            }

            return false;
        }

        /// <summary>
        /// The lines both shapes of an entry share: the comment, <c>completed</c> and <c>outcome</c>, and the <c>try</c> that
        /// reads the receiver's status, computes the outcome and returns a faulted task from its <c>catch</c>.
        /// </summary>
        private static void EmitAttempt(Template.FastPathNode node, Backend backend, List<string> output, string i1, string result, string receiver, string name, string arguments)
        {
            var i2 = i1 + "    ";
            var i3 = i2 + "    ";
            if (node.Comment != null)
            {
                foreach (var line in node.Comment) output.Add(Template.Substitute(line, backend));
            }
            else
            {
                output.Add(i1 + DefaultComment);
            }

            output.Add(i1 + "var completed = false;");
            // A result that is a type parameter (Match's TResult, Finally's TOut) may be a non-nullable reference type, so
            // its default needs the null-forgiving operator under #nullable enable (#107); outcome is read only once the
            // entry has assigned it. A Result<_, _> is a struct and keeps the plain default.
            output.Add(i1 + result + " outcome = default" + (IsTypeParameter(result) ? "!" : string.Empty) + ";");
            output.Add(i1 + "try");
            output.Add(i1 + "{");
            output.Add(i2 + "if (" + receiver + ".Status == UniTaskStatus.Succeeded)");
            output.Add(i2 + "{");
            if (node.Entry != null)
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

        /// <summary>Whether the result type is a bare type parameter such as TResult, not a constructed type.</summary>
        private static bool IsTypeParameter(string type)
        {
            return TypeParameter.IsMatch(type);
        }

        private static TemplateException Refused(Template template, Template.FastPathNode node, string why)
        {
            return new TemplateException(template.Name, node.Line, "@fastpath: " + why);
        }
    }
}
