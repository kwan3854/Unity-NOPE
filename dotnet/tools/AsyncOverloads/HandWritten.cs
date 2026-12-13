using System;
using System.Collections.Generic;

namespace NOPE.Tools.AsyncOverloads
{
    /// <summary>
    /// The hand-written <c>#if</c>s of the runtime that name a backend symbol (<see cref="Backend.AllSymbols"/>) outside a
    /// generated block. <c>check</c> refuses every other one: an async overload belongs in the template of its
    /// operation, or the two backends drift apart again (#101). Each entry is one file and one condition, with the
    /// number of such <c>#if</c>s in it and the reason it is not generated. An entry that no longer matches fails too.
    /// The list is empty since #206 generated the web-request adapter, the last such code (a template's
    /// <c>@condition</c> gives a generated block a module's condition too). Build a new entry's condition from
    /// <see cref="Backend"/> with <see cref="Entry.For"/>, so that a changed backend condition fails <c>check</c> until
    /// the file says the same.
    /// </summary>
    internal static class HandWritten
    {
        public static readonly IReadOnlyList<Entry> Entries = Array.Empty<Entry>();

        internal sealed class Entry
        {
            /// <summary>An entry with a condition written out (tests).</summary>
            public Entry(string path, string condition, int count, string reason)
            {
                Path = path;
                Condition = condition;
                Count = count;
                Reason = reason;
            }

            private Entry(string path, Backend backend, string condition, int count, string reason)
                : this(path, condition, count, reason)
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

            /// <summary>The entry of code under <paramref name="backend"/>'s condition.</summary>
            public static Entry For(string path, Backend backend, int count, string reason)
            {
                return new Entry(path, backend, backend.Condition, count, reason);
            }
        }
    }
}
