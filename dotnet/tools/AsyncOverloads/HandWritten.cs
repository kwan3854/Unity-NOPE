using System.Collections.Generic;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// The hand-written <c>#if</c>s of the runtime that name a backend (NOPE_UNITASK, NOPE_AWAITABLE) outside a
    /// generated block. <c>check</c> refuses every other one: an async overload belongs in the template of its
    /// operation, or the two backends drift apart again (#101). Each entry is one file and one condition, with the
    /// number of such <c>#if</c>s in it and the reason it is not generated. An entry that no longer matches fails too.
    /// </summary>
    internal static class HandWritten
    {
        public static readonly IReadOnlyList<Entry> Entries = new[]
        {
            new Entry(
                "Core/Unity/NopeWebRequest.UniTask.cs",
                "NOPE_WEBREQUEST_SUPPORT && NOPE_UNITASK",
                1,
                "The UnityWebRequest adapter (#147): one whole file per backend under the module's condition, with the backend in the method names (GetTextUniTask); not an operation with the three async shapes."),
            new Entry(
                "Core/Unity/NopeWebRequest.Awaitable.cs",
                "NOPE_WEBREQUEST_SUPPORT && NOPE_AWAITABLE",
                1,
                "The Awaitable half of the adapter above (GetTextAwaitable)."),
            new Entry(
                "Core/Result/Result.Combine.Sync.cs",
                "NOPE_AWAITABLE",
                1,
                "Holds only a commented-out using directive; nothing in it compiles."),
        };

        internal sealed class Entry
        {
            public Entry(string path, string condition, int count, string reason)
            {
                Path = path;
                Condition = condition;
                Count = count;
                Reason = reason;
            }

            /// <summary>The file, relative to Packages/Unity-NOPE/Runtime/.</summary>
            public string Path { get; }

            public string Condition { get; }

            public int Count { get; }

            public string Reason { get; }
        }
    }
}
