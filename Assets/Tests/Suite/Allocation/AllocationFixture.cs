using System;
using System.Collections.Generic;
using System.Text;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>The tables of docs/testing/allocation-baseline.md, in the order they are printed.</summary>
    public static class Sections
    {
        public const string Sync = "Synchronous API";
        public const string UniTask = "UniTask API, completed inputs";
        public const string UniTaskPending = "UniTask API, pending inputs";
        public const string Awaitable = "Awaitable API, completed inputs";
        public const string AwaitablePending = "Awaitable API, pending inputs";

        // The Unity adapters (#147) have tables of their own, split by the builds that compile them: every
        // build has NopeError, only a build with the module defines (NOPE_WEBREQUEST_SUPPORT,
        // NOPE_JSONSERIALIZE_SUPPORT) has NopeJson and NopeWebRequest, and each flavor its own requests.
        // A .NET build rewrites every table it has cases for, so two builds must never write different rows
        // into one table.
        public const string AdapterError = "Unity adapters: NopeError";
        public const string AdapterModules = "Unity adapters: NopeJson and ToResult";
        public const string AdapterUniTask = "Unity adapters: UniTask requests";
        public const string AdapterAwaitable = "Unity adapters: Awaitable requests";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Sync, UniTask, UniTaskPending, Awaitable, AwaitablePending, AdapterError, AdapterModules, AdapterUniTask, AdapterAwaitable,
        };

        public static bool IsAwaitable(string section)
        {
            return section == Awaitable || section == AwaitablePending || section == AdapterAwaitable;
        }

        /// <summary>The table of the pending inputs of an asynchronous table.</summary>
        public static string PendingOf(string section)
        {
            return section == UniTask ? UniTaskPending : section == Awaitable ? AwaitablePending : null;
        }

        /// <summary>A table of calls on pending inputs: .NET only, so it has no Unity columns.</summary>
        public static bool IsPending(string section)
        {
            return section == UniTaskPending || section == AwaitablePending;
        }
    }

    /// <summary>
    /// The allocation suite (#72): what every public member allocates today, per path, as an assertion.
    ///
    /// A test names the members of one family and their paths. Each path is one call with a callback that
    /// captures nothing and a payload that is a value type, so whatever is allocated, the library allocated it:
    /// <code>
    /// Check(Sections.Sync,
    ///     Member("ResultExtensions.Map(Result&lt;TOriginal, E&gt;, Func&lt;TOriginal, TNew&gt;)")
    ///         .Zero("success", () => Keep(Ok.Map(x => x + 1)))
    ///         .Zero("failure", () => Keep(Err.Map(x => x + 1))));
    /// </code>
    /// On .NET the number is exact (<see cref="AllocAssert.Bytes"/>: one byte more fails). In Unity the case
    /// asserts "nothing" or "something" (the GC.Alloc recorder), and <see cref="MemberCases.Differs"/> names the
    /// runtimes where that is not what .NET does. The numbers are today's: a regression guard, not a budget.
    ///
    /// The code must be compiled with optimizations. Without them every <c>async</c> method allocates its
    /// state machine and a number says nothing about the library, so the tests fail and say how to run them.
    /// docs/testing/allocation-baseline.md is the table of all cases; AllocationCatalogueTests keeps it
    /// current and checks that no public member is missing.
    /// </summary>
    public abstract class AllocationFixture
    {
        protected const string Throws = "an exception is thrown: the runtime allocates it and its stack trace";
        protected const string Enumerator = "the enumerator of the sequence, behind IEnumerable<T>";

        /// <summary>
        /// The difference of the Unity 7 editor (alpha, .NET 10) where the call site knows that the sequence is an
        /// array and the method takes no callback. Measured in 7000.0.0a23: nothing in the editor, the enumerator
        /// in the CoreCLR player.
        /// </summary>
        protected const string EnumeratorOnTheStack =
            "the editor of Unity 7 (alpha, .NET 10) allocates nothing here and its player allocates the enumerator: .NET 10 can keep the enumerator of an array on the stack, and of the two only the editor was seen to do it";

        /// <summary>What the asynchronous CombineValues over an array allocates, on every path.</summary>
        protected const string ValuesArray = "the array of the values, created before the first input is read";

        /// <summary>The difference of the Awaitable flavor in Unity on a path that leaves an input task alone (#60).</summary>
        protected const string NotAwaited =
            "in Unity an Awaitable that is never awaited does not return to the pool, and this path does not await every input (#60): the next input is a new object";

        /// <summary>What ToString() of a Result or a Maybe allocates (#90).</summary>
        protected const string PrintedText = "the text it returns";

        /// <summary>What ToString() of a Result or a Maybe allocates with a value-type payload (#90).</summary>
        protected const string PrintedBoxedText = "the text it returns, and the box of the value-type payload";

        // The inputs exist before a case runs: what a case allocates, the call under test allocated.
        protected static readonly Result<int, string> Ok = Result<int, string>.Success(1);
        protected static readonly Result<int, string> OkAgain = Result<int, string>.Success(1);
        protected static readonly Result<int, string> Err = Result<int, string>.Failure("e1");
        protected static readonly Result<int, string> ErrAgain = Result<int, string>.Failure("e1");
        protected static readonly Result<Unit, string> UnitOk = Result<Unit, string>.Success(Unit.Value);
        protected static readonly Result<Unit, string> UnitErr = Result<Unit, string>.Failure("e1");
        protected static readonly Maybe<int> Some = Maybe<int>.From(1);
        protected static readonly Maybe<int> SomeAgain = Maybe<int>.From(1);
        protected static readonly Maybe<int> None = Maybe<int>.None;
        protected static readonly Maybe<int> OtherNone = Maybe<int>.None;
        protected static readonly Exception Missing = new InvalidOperationException("missing");
        protected static readonly IDictionary<int, int> Lookup = new Dictionary<int, int> { { 1, 10 }, { 2, 20 } };
        protected static readonly int[] Numbers = { 1, 2, 3 };
        protected static readonly int[] NoNumbers = new int[0];
        protected static readonly List<int> NumberList = new List<int> { 1, 2, 3 };
        protected static readonly IEnumerable<int> NumberSequence = Numbers;
        protected static readonly Maybe<int>[] Maybes = { Maybe<int>.From(1), Maybe<int>.None, Maybe<int>.From(3) };
        protected static readonly IEnumerable<Maybe<int>> MaybeSequence = Maybes;

        /// <summary>
        /// The states of the state-passing cases (#81): a reference and a ValueTuple with a reference inside. A state is
        /// passed by value to the callback, so neither allocates; a lambda that reads it captures nothing.
        /// </summary>
        protected static readonly CaseState RefState = new CaseState(2);
        protected static readonly (int Bonus, string Label) TupleState = (2, "t");

        /// <summary>A reference-type state of the state-passing cases (#81).</summary>
        protected sealed class CaseState
        {
            public CaseState(int bonus) => Bonus = bonus;

            public int Bonus { get; }
        }

        protected static MemberCases Member(string member)
        {
            return new MemberCases(member);
        }

        /// <summary>Asserts every case; one failure lists all the cases that differ.</summary>
        protected static void Check(string section, params MemberCases[] members)
        {
            AllocationRun.Check(section, members);
        }

        /// <summary>Stores the result of the call, so that neither compiler removes the call.</summary>
        protected static void Keep<T>(T value)
        {
            Sink<T>.Value = value;
        }

        /// <summary>Enumerates a sequence without allocating anything but its enumerator.</summary>
        protected static int Sum(IEnumerable<int> values)
        {
            var sum = 0;
            foreach (var value in values) sum += value;
            return sum;
        }

        private static class Sink<T>
        {
            public static T Value;
        }
    }

    /// <summary>Runs the cases of a test, or only collects them (for the catalogue).</summary>
    public static class AllocationRun
    {
        /// <summary>
        /// The scripting define of a run that compiles C# without optimizations on purpose (the debug job of CI,
        /// the test scripts with --debug-code). Such a run exists for the behaviour suite; the allocation cases
        /// report themselves as skipped there. Without the define, unoptimized code fails every allocation test.
        /// </summary>
        public const string DebugCodeDefine = "NOPE_DEBUG_CODE";

        public const string UnoptimizedCode =
            "The allocation suite needs optimized C#: without it every async method allocates its state machine and no "
            + "number here describes the library. On .NET run `dotnet test -c Release`. In Unity run scripts/test-mono, "
            + "scripts/test-il2cpp or scripts/test-coreclr (the editor gets -releaseCodeOptimization, the test player "
            + "-optimize+), or switch the editor to Release mode. A run that compiles without optimizations on purpose "
            + "defines " + DebugCodeDefine + " (the scripts do with --debug-code) and skips the allocation cases. "
            + "docs/testing/README.md, \"The allocation suite\".";

        public const string OptimizedCodeInADebugRun =
            "This run defines " + DebugCodeDefine + ", which says that its C# is compiled without optimizations, but the "
            + "code is optimized. Remove the define: with it, a run that loses its optimizations would skip the "
            + "allocation cases instead of failing. docs/testing/README.md, \"The allocation suite\".";

        /// <summary>True in a run that says it compiles C# without optimizations (<see cref="DebugCodeDefine"/>).</summary>
        public static bool DeclaresDebugCode
        {
            get
            {
#if NOPE_DEBUG_CODE
                return true;
#else
                return false;
#endif
            }
        }

        [ThreadStatic]
        private static List<KeyValuePair<string, AllocCase>> _collected;
#if !UNITY_5_3_OR_NEWER
        [ThreadStatic]
        private static List<string> _forcedGcFailures;

        [ThreadStatic]
        private static int _forcedGcCases;
#endif

        /// <summary>The Unity runtime of this run; <see cref="On.None"/> on .NET.</summary>
        public static On Unity
        {
            get
            {
#if !UNITY_5_3_OR_NEWER
                return On.None;
#elif ENABLE_IL2CPP
                return On.Il2Cpp;
#elif ENABLE_CORECLR && UNITY_EDITOR
                return On.CoreClrEditor;
#elif ENABLE_CORECLR
                return On.CoreClrPlayer;
#else
                return On.Mono;
#endif
            }
        }

        /// <summary>
        /// Runs <paramref name="tests"/> with every <see cref="Check"/> only recording its cases, and returns them
        /// with their sections in the order they were declared.
        /// </summary>
        public static List<KeyValuePair<string, AllocCase>> Collect(Action tests)
        {
            if (_collected != null) throw new InvalidOperationException("Collect is already running on this thread.");
            var collected = new List<KeyValuePair<string, AllocCase>>();
            _collected = collected;
            try
            {
                tests();
            }
            finally
            {
                _collected = null;
            }

            return collected;
        }
#if !UNITY_5_3_OR_NEWER

        /// <summary>
        /// Runs <paramref name="tests"/> so each fixture's setup and teardown still wrap <see cref="Check"/>,
        /// verifying that every measured case keeps its exact per-framework baseline byte count across a forced
        /// Gen 2 collection and a mid-window Gen 0 collection (#170, #163).
        /// </summary>
        internal static int CheckWithForcedGc(Action tests, out List<string> failures)
        {
            if (_collected != null || _forcedGcFailures != null)
            {
                throw new InvalidOperationException("Another AllocationRun mode is already active on this thread.");
            }

            AllocAssert.EnsureMeasurementWorks();
            if (!AllocAssert.OptimizedCode) throw new AssertionException(UnoptimizedCode);

            failures = new List<string>();
            _forcedGcFailures = failures;
            _forcedGcCases = 0;
            try
            {
                tests();
                return _forcedGcCases;
            }
            finally
            {
                _forcedGcFailures = null;
                _forcedGcCases = 0;
            }
        }
#endif

        public static void Check(string section, MemberCases[] members)
        {
            if (_collected != null)
            {
                foreach (var member in members)
                    foreach (var allocCase in member.Cases)
                        _collected.Add(new KeyValuePair<string, AllocCase>(section, allocCase));
                return;
            }
#if !UNITY_5_3_OR_NEWER
            if (_forcedGcFailures != null)
            {
                CheckForcedGc(section, members);
                return;
            }
#endif

            // A runtime that records nothing fails here, in every test, instead of passing every zero.
            AllocAssert.EnsureMeasurementWorks();
            if (!AllocAssert.OptimizedCode)
            {
                // Skipped, and reported as skipped, only where the run says that its code is not optimized. Gate 8
                // reads the issue from the literal of this call, so the reason is written out here.
                if (DeclaresDebugCode)
                {
                    Assert.Ignore(
                        "This run compiles C# without optimizations on purpose (NOPE_DEBUG_CODE is defined): every async "
                        + "method allocates its state machine, so the allocation cases are not checked here (#162). They "
                        + "are checked in every run on optimized C#. docs/testing/README.md, \"The allocation suite\".");
                }

                throw new AssertionException(UnoptimizedCode);
            }

            var awaitable = Sections.IsAwaitable(section);
            var cases = 0;
            var failures = new List<string>();
            foreach (var member in members)
            {
                foreach (var allocCase in member.Cases)
                {
                    if (allocCase.Kind == CaseKind.NotMeasured) continue;
                    cases++;
                    try
                    {
                        CheckCase(section, allocCase, awaitable);
                    }
                    catch (AssertionException e)
                    {
                        failures.Add(e.Message);
                    }
                }
            }

            if (cases == 0) throw new AssertionException(section + ": no case was checked");
            if (failures.Count == 0) return;

            var text = new StringBuilder(section + ": " + failures.Count + " of " + cases + " cases do not allocate what the baseline says");
            foreach (var failure in failures) text.Append(Environment.NewLine).Append(failure);
            throw new AssertionException(text.ToString());
        }

#if !UNITY_5_3_OR_NEWER
        private static void CheckForcedGc(string section, MemberCases[] members)
        {
            var awaitable = Sections.IsAwaitable(section);
            var dotnetMajor = Environment.Version.Major;
            var midpoint = AllocAssert.MeasuredCalls / 2;

            foreach (var member in members)
            {
                foreach (var allocCase in member.Cases)
                {
                    if (allocCase.Kind == CaseKind.NotMeasured) continue;
                    _forcedGcCases++;

                    var action = allocCase.Action;
                    var expected = allocCase.BytesOn(dotnetMajor, awaitable);
                    var expectedTotal = expected * AllocAssert.MeasuredCalls;

                    for (var i = 0; i < AllocAssert.WarmupCalls; i++) action();

                    GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);

                    // GC.Collect allocates 0 B on the calling thread, so a mid-window Gen 0 collection keeps the
                    // 64-call byte count exact while catching any weakly held cache evicted between calls.
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    for (var i = 0; i < AllocAssert.MeasuredCalls; i++)
                    {
                        if (i == midpoint) GC.Collect(0, GCCollectionMode.Forced, blocking: true, compacting: true);
                        action();
                    }

                    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                    if (allocated != expectedTotal)
                    {
                        _forcedGcFailures.Add(section + " | " + allocCase.Name + ": allocated " + allocated + " B in "
                            + AllocAssert.MeasuredCalls + " calls after forced Gen 2 + mid-window Gen 0 GC, expected "
                            + expectedTotal + " B (" + expected + " B per call)");
                    }
                }
            }
        }
#endif

        private static void CheckCase(string section, AllocCase allocCase, bool awaitable)
        {
#if UNITY_5_3_OR_NEWER
            var expected = allocCase.AllocatesOn(Unity, awaitable);
            var measured = AllocAssert.Measured(allocCase.Action);
            if (AllocationBaseline.TargetPath != null)
            {
                // For the baseline: on Mono and IL2CPP the byte counter also counts the other threads, so the bytes
                // of a case that allocates are the smallest of some more measurements.
                for (var i = 0; i < 4 && measured.Allocated && measured.HasBytes; i++)
                {
                    var again = AllocAssert.Measured(allocCase.Action);
                    if (again.Allocated && again.HasBytes && again.TotalBytes < measured.TotalBytes) measured = again;
                }

                if (!allocCase.DiffersFromItsColumnOn(Unity, awaitable)) AllocationBaseline.Record(section, allocCase, measured);
            }

            if (measured.Allocated == expected) return;
            throw new AssertionException(allocCase.Name + (measured.Allocated
                ? " allocated " + measured + ", expected no allocation"
                : " allocated nothing, expected an allocation"));
#else
            var expected = allocCase.BytesOn(Environment.Version.Major, awaitable);
            if (expected < 0)
            {
                throw new AssertionException(
                    allocCase.Name + " has no number for the Awaitable double (OnDouble); it allocates "
                    + AllocAssert.Measured(allocCase.Action));
            }

            AllocAssert.Bytes(expected, allocCase.Action, allocCase.Name);
#endif
        }
    }
}
