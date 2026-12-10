using System.Collections.Generic;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// The hand-written <c>#if</c>s of the runtime that name a backend symbol (<see cref="Backend.AllSymbols"/>) outside a
    /// generated block. <c>check</c> refuses every other one: an async overload belongs in the template of its
    /// operation, or the two backends drift apart again (#101). Each entry is one file and one condition, with the
    /// number of such <c>#if</c>s in it and the reason it is not generated. An entry that no longer matches fails too.
    /// The conditions are built from <see cref="Backend"/>, so a changed backend condition fails <c>check</c> until the
    /// files say the same.
    /// </summary>
    internal static class HandWritten
    {
        private const string WebRequestUniTask = "Core/Unity/NopeWebRequest.UniTask.cs";

        public static readonly IReadOnlyList<Entry> Entries = new[]
        {
            Entry.For(
                WebRequestUniTask,
                Backend.UniTask,
                "NOPE_WEBREQUEST_SUPPORT",
                1,
                "The UnityWebRequest adapter (#147), one whole file per backend under the module's condition. The tool cannot generate it: one template fills one file, with the pairs of both backends, and a generated pair inside another #if is refused. A per-template extra condition is #206."),
            Entry.For(
                "Core/Unity/NopeWebRequest.Awaitable.cs",
                Backend.Awaitable,
                "NOPE_WEBREQUEST_SUPPORT",
                1,
                "The Awaitable half of the adapter above. check compares it with the UniTask file, backend names swapped, until #206 generates both.",
                twinOf: WebRequestUniTask),
            Entry.For(
                "Core/Result/Result.Combine.Sync.cs",
                Backend.Awaitable,
                null,
                1,
                "Holds only a commented-out using directive; nothing in it compiles. Kept so the first output of #101 equals the hand-written text; #203 removes it."),
        };

        internal sealed class Entry
        {
            /// <summary>An entry with a condition written out (tests).</summary>
            public Entry(string path, string condition, int count, string reason, string twinOf = null)
            {
                Path = path;
                Condition = condition;
                Count = count;
                Reason = reason;
                TwinOf = twinOf;
            }

            private Entry(string path, Backend backend, string condition, int count, string reason, string twinOf)
                : this(path, condition, count, reason, twinOf)
            {
                Backend = backend;
            }

            /// <summary>The file, relative to Packages/Unity-NOPE/Runtime/.</summary>
            public string Path { get; }

            public string Condition { get; }

            /// <summary>The backend the condition is built from (null for an entry written out).</summary>
            public Backend Backend { get; }

            public int Count { get; }

            public string Reason { get; }

            /// <summary>
            /// The UniTask file (an entry of the list) that this Awaitable file must equal with the backend names swapped:
            /// its <c>#if</c> condition, the <c>using</c> of the task type's namespace, and the task type in every name.
            /// </summary>
            public string TwinOf { get; }

            /// <summary>
            /// The entry of code under <paramref name="backend"/>'s condition, and under <paramref name="module"/>'s too
            /// unless it is null (<see cref="Backend.Within"/>).
            /// </summary>
            public static Entry For(string path, Backend backend, string module, int count, string reason, string twinOf = null)
            {
                return new Entry(path, backend, module == null ? backend.Condition : backend.Within(module), count, reason, twinOf);
            }
        }
    }
}
