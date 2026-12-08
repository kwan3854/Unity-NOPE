#if NOPE_UNITASK || NOPE_AWAITABLE
using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// sync ≡ async matrix for the five task-receiver Maybe overloads: Or(Maybe), Or(T), ToResult,
    /// GetValueOrDefault and GetValueOrThrow (docs/testing/behavior-contract.md, sections 3, 6 and 8).
    /// </summary>
    public sealed class TaskReceiverTests
    {
        private static readonly Maybe<int>[] IntReceivers =
        {
            Maybe<int>.From(10),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        private static readonly Maybe<string>[] StringReceivers =
        {
            Maybe<string>.From("keep"),
            Maybe<string>.None,
        };

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void TaskReceivers_UniTask_SyncEqualsAsync_ForEveryInputState()
        {
            UniTaskEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.Or(Maybe) with fallback value",
                IntReceivers,
                m => m.Or(Maybe<int>.From(20)),
                m => m.Or(Maybe<int>.From(20)));

            UniTaskEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.Or(Maybe) with None fallback",
                IntReceivers,
                m => m.Or(Maybe<int>.None),
                m => m.Or(Maybe<int>.None));

            UniTaskEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.Or(T)",
                IntReceivers,
                m => m.Or(40),
                m => m.Or(40));

            UniTaskEquivalence.Inputs<Maybe<string>, Maybe<string>>(
                "Maybe.Or(T) null fallback (X4, #62)",
                StringReceivers,
                m => m.Or((string)null),
                m => m.Or((string)null));

            UniTaskEquivalence.Inputs<Maybe<int>, Result<int, string>>(
                "Maybe.ToResult",
                IntReceivers,
                m => m.ToResult("missing"),
                m => m.ToResult("missing"));

            UniTaskEquivalence.Inputs<Maybe<int>, int>(
                "Maybe.GetValueOrDefault (explicit default)",
                IntReceivers,
                m => m.GetValueOrDefault(99),
                m => m.GetValueOrDefault(99));

            UniTaskEquivalence.Inputs<Maybe<int>, int>(
                "Maybe.GetValueOrDefault (omitted default)",
                IntReceivers,
                m => m.GetValueOrDefault(),
                m => m.GetValueOrDefault());

            var custom = new InvalidOperationException("custom missing");
            UniTaskEquivalence.Inputs<Maybe<int>, int>(
                "Maybe.GetValueOrThrow (custom exception)",
                IntReceivers,
                m => m.GetValueOrThrow(custom),
                m => m.GetValueOrThrow(custom));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void TaskReceivers_Awaitable_SyncEqualsAsync_ForEveryInputState()
        {
            AwaitableEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.Or(Maybe) with fallback value",
                IntReceivers,
                m => m.Or(Maybe<int>.From(20)),
                m => m.Or(Maybe<int>.From(20)));

            AwaitableEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.Or(Maybe) with None fallback",
                IntReceivers,
                m => m.Or(Maybe<int>.None),
                m => m.Or(Maybe<int>.None));

            AwaitableEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.Or(T)",
                IntReceivers,
                m => m.Or(40),
                m => m.Or(40));

            AwaitableEquivalence.Inputs<Maybe<string>, Maybe<string>>(
                "Maybe.Or(T) null fallback (X4, #62)",
                StringReceivers,
                m => m.Or((string)null),
                m => m.Or((string)null));

            AwaitableEquivalence.Inputs<Maybe<int>, Result<int, string>>(
                "Maybe.ToResult",
                IntReceivers,
                m => m.ToResult("missing"),
                m => m.ToResult("missing"));

            AwaitableEquivalence.Inputs<Maybe<int>, int>(
                "Maybe.GetValueOrDefault (explicit default)",
                IntReceivers,
                m => m.GetValueOrDefault(99),
                m => m.GetValueOrDefault(99));

            AwaitableEquivalence.Inputs<Maybe<int>, int>(
                "Maybe.GetValueOrDefault (omitted default)",
                IntReceivers,
                m => m.GetValueOrDefault(),
                m => m.GetValueOrDefault());

            var custom = new InvalidOperationException("custom missing");
            AwaitableEquivalence.Inputs<Maybe<int>, int>(
                "Maybe.GetValueOrThrow (custom exception)",
                IntReceivers,
                m => m.GetValueOrThrow(custom),
                m => m.GetValueOrThrow(custom));
        }
#endif
    }
}
#endif
