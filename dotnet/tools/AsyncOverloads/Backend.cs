using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// One flavor of the async overloads, and the one place where its <c>#if</c> condition is written (#101). Every
    /// generated block of the runtime opens with <see cref="Condition"/>, after its template's <c>@condition</c> when it
    /// has one (<see cref="Within"/>, #206); changing it here and running <c>generate</c> changes every generated file.
    /// The rest follows from this table or fails until it is changed too:
    /// <list type="bullet">
    /// <item>the symbols <c>check</c> refuses in a hand-written <c>#if</c> are <see cref="AllSymbols"/>;</item>
    /// <item>the conditions of <see cref="HandWritten"/> are built from <see cref="Condition"/>, so <c>check</c> fails until
    /// a hand-written file says the same (the list is empty since #206);</item>
    /// <item>a test keeps <c>dotnet/tools/ApiCoverage/BuildRegions.cs</c>'s conditions equal to the conditions of the
    /// generated blocks (this table, and each <c>@condition</c> with it) and to <see cref="HandWritten"/>.</item>
    /// </list>
    /// Only the asmdef's <c>versionDefines</c> are by hand: they define the symbols, they do not name the condition.
    /// </summary>
    internal sealed class Backend
    {
        // First: static fields are initialised in text order, and the backends below need it.
        private static readonly Regex Identifier = new Regex(@"[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Compiled);

        public static readonly Backend UniTask = new Backend("UniTask", "NOPE_UNITASK", "Cysharp.Threading.Tasks", "UniTask", "Async");

        public static readonly Backend Awaitable = new Backend("Awaitable", "NOPE_AWAITABLE", "UnityEngine", "Awaitable", "Awaitable");

        /// <summary>The backends in the order their blocks appear in a runtime file.</summary>
        public static readonly IReadOnlyList<Backend> All = new[] { UniTask, Awaitable };

        /// <summary>Every symbol a backend's condition reads: a hand-written <c>#if</c> that names one is refused.</summary>
        public static readonly IReadOnlyList<string> AllSymbols = All.SelectMany(b => b.Symbols).Distinct().ToArray();

        /// <summary>
        /// The condition of #82's synchronous fast path of the UniTask task-receiver overloads: Unity's Mono and IL2CPP,
        /// and the .NET build that the tests, coverage and mutation testing measure (docs/design/02-async-architecture.md,
        /// A-1). Only the UniTask blocks use it.
        /// </summary>
        public const string FastPathCondition = "ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH";

        internal Backend(string name, string condition, string usingNamespace, string taskType, string suffix)
        {
            Name = name;
            Condition = condition;
            UsingNamespace = usingNamespace;
            TaskType = taskType;
            Suffix = suffix;
            Symbols = SymbolsOf(condition);
        }

        /// <summary>The name of the backend in messages and in the template directives (<c>@uniTask</c>, <c>@awaitable</c>).</summary>
        public string Name { get; }

        /// <summary>The <c>#if</c> condition of the backend's blocks.</summary>
        public string Condition { get; }

        /// <summary>The symbols <see cref="Condition"/> reads, in order.</summary>
        public IReadOnlyList<string> Symbols { get; }

        /// <summary>The namespace of the task type, imported at the top of every generated file.</summary>
        public string UsingNamespace { get; }

        /// <summary>What <c>$Task</c> stands for.</summary>
        public string TaskType { get; }

        /// <summary>
        /// What <c>$Async</c> stands for: the suffix of the parameter names that differ between the backends
        /// (<c>predicateAsync</c> and <c>predicateAwaitable</c>). Parameter names are public API, so the two stay.
        /// </summary>
        public string Suffix { get; }

        /// <summary>The symbols of a condition: its identifiers, without 'true' and 'false'.</summary>
        public static IReadOnlyList<string> SymbolsOf(string condition)
        {
            return Identifier.Matches(condition).Select(m => m.Value).Where(s => s != "true" && s != "false").Distinct().ToArray();
        }

        /// <summary>
        /// The condition of code that needs this backend and a module (<c>NOPE_WEBREQUEST_SUPPORT</c>, a template's
        /// <c>@condition</c>): the module, then <see cref="Condition"/>, in parentheses unless it is one symbol.
        /// </summary>
        public string Within(string module)
        {
            var single = Symbols.Count == 1 && Condition.Trim() == Symbols[0];
            return module + " && " + (single ? Condition : "(" + Condition + ")");
        }
    }
}
