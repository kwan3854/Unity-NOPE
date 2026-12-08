using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Async
{
    /// <summary>
    /// Result.Map, asynchronous overloads. Every test is a plain synchronous [Test]: the test completes
    /// the pending inputs itself, so there is no PlayerLoop, no thread and no clock involved.
    /// </summary>
    public sealed class ResultMapAsyncTests
    {
        private static readonly Result<int, string>[] Sources =
        {
            Result<int, string>.Success(3),
            Result<int, string>.Success(0),
            Result<int, string>.Failure("e1"),
        };

#if NOPE_UNITASK
        [Test]
        public void Map_UniTask_PendingSource_RunsTheSelectorOnlyAfterTheSourceCompletes()
        {
            var source = new ManualUniTask<Result<int, string>>();
            var trace = new Trace();

            var probe = UniTaskProbe.Observe(() => source.Task.Map(x =>
            {
                trace.Add("selector", x);
                return x + 1;
            }));

            Assert.That(probe.IsPending, Is.True, "Map completed before its source");
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the source completed");

            source.SetResult(Result<int, string>.Success(41));

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            UniTaskEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map", Sources, x => x * 2 + 1,
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f));
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        public void Map_Awaitable_PendingSource_RunsTheSelectorOnlyAfterTheSourceCompletes()
        {
            var source = new ManualAwaitable<Result<int, string>>();
            var trace = new Trace();

            var probe = AwaitableProbe.Observe(() => source.Task.Map(x =>
            {
                trace.Add("selector", x);
                return x + 1;
            }));

            Assert.That(probe.IsPending, Is.True, "Map completed before its source");
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran before the source completed");

            source.SetResult(Result<int, string>.Success(41));

            Expect.Equal(probe.Outcome, Outcome<Result<int, string>>.OfValue(Result<int, string>.Success(42)));
            Assert.That(trace.ToString(), Is.EqualTo("[selector(41)]"));
            Assert.That(probe.CompletionCount, Is.EqualTo(1));
        }

        [Test]
        public void Map_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState()
        {
            AwaitableEquivalence.Unary<Result<int, string>, int, int, Result<int, string>>(
                "Result.Map", Sources, x => x * 2 + 1,
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f),
                (r, f) => r.Map(f));
        }
#endif
    }
}
