using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// Result.Map. The asynchronous overloads are compared with the synchronous one for every state of
    /// the receiver and of the selector (contract section 3, A1 to A6). Every test is a plain
    /// synchronous [Test]: the test completes the pending inputs itself.
    /// </summary>
    public sealed class MapTests
    {
        private static readonly Result<int, string>[] Receivers =
        {
            Result<int, string>.Success(3),
            Result<int, string>.Success(0),
            Result<int, string>.Failure("e1"),
            default,
        };

#if NOPE_UNITASK
        [Test]
        public void Map_UniTask_PendingReceiver_RunsTheSelectorOnlyAfterTheReceiverCompletes()
        {
            var receiver = new ManualUniTask<Result<int, string>>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => receiver.Task.Map(x =>
            {
                trace.Add("selector", x);
                return x + 1;
            }));

            Assert.That(probe.IsPending, Is.True, "Map completed before its receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the receiver completed");

            receiver.SetResult(Result<int, string>.Success(41));

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
            Assert.That(receiver.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map", Receivers, x => x * 2 + 1,
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f));
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        public void Map_Awaitable_PendingReceiver_RunsTheSelectorOnlyAfterTheReceiverCompletes()
        {
            var receiver = new ManualAwaitable<Result<int, string>>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => receiver.Task.Map(x =>
            {
                trace.Add("selector", x);
                return x + 1;
            }));

            Assert.That(probe.IsPending, Is.True, "Map completed before its receiver");
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the receiver completed");

            receiver.SetResult(Result<int, string>.Success(41));

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map", Receivers, x => x * 2 + 1,
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f));
        }
#endif
    }
}
