#if UNITY_5_3_OR_NEWER && NOPE_AWAITABLE
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NOPE.Tests.Suite.Maybes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NOPE.Tests.Suite.UnitySmoke
{
    /// <summary>
    /// The Unity smoke set of docs/testing/test-architecture.md, section 3, Awaitable flavor: what the
    /// deterministic suite cannot show, because it completes every source inline on the test thread.
    /// The tests assert values and threads, never timing. At most ten per flavor; Unity only.
    /// </summary>
    [Category("UnityOnly")]
    public sealed class AwaitableSmokeTests
    {
        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Chain_Awaitable_SourceCompletesOnALaterFrame()
        {
            return Run(ChainBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Continuation_Awaitable_RunsOnTheThreadThatCompletesTheSource()
        {
            // A6: the library neither switches thread nor captures a context.
            var main = Thread.CurrentThread.ManagedThreadId;
            var source = new AwaitableCompletionSource<Result<int, string>>();
            var selectorThread = 0;
            var chain = source.Awaitable.Map(x =>
            {
                selectorThread = Thread.CurrentThread.ManagedThreadId;
                return x + 1;
            });

            var completingThread = 0;
            var completer = Task.Run(() =>
            {
                completingThread = Thread.CurrentThread.ManagedThreadId;
                source.SetResult(Result<int, string>.Success(1));
            });
            while (!completer.IsCompleted) yield return null;
            completer.Wait();

            var awaiter = chain.GetAwaiter();
            Assert.That(awaiter.IsCompleted, Is.True, "Map completed when its source did");
            Expect.Equal(awaiter.GetResult(), Result<int, string>.Success(2));
            Assert.That(completingThread, Is.Not.EqualTo(main), "the source was completed from a background thread");
            Assert.That(selectorThread, Is.EqualTo(completingThread), "the selector ran on the thread that completed the source");
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Callback_Awaitable_RoundTripToABackgroundThreadAndBack()
        {
            return Run(RoundTripBody());
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator MaybeAlive_Awaitable_DestroyIsDeferredUntilNextFrame()
        {
            var host = new GameObject("nope-smoke-destroy-host-awaitable");
            var hostCompOnly = new GameObject("nope-smoke-destroy-comp-awaitable");
            try
            {
                var comp = host.AddComponent<MaybeAliveTestBehaviour>();
                var transform = host.transform;
                var compOnly = hostCompOnly.AddComponent<MaybeAliveTestBehaviour>();

                var maybeGo = Maybe<GameObject>.From(host);
                var maybeComp = Maybe<MaybeAliveTestBehaviour>.From(comp);
                var maybeTransform = Maybe<Transform>.From(transform);
                var maybeIface = Maybe<IMaybeAliveTestTarget>.From(comp);
                var maybeObj = Maybe<object>.From(comp);
                var maybeCompOnly = Maybe<MaybeAliveTestBehaviour>.From(compOnly);

                // Deferred destruction: alive during the current frame, dead on the next frame.
                Object.Destroy(host);
                Object.Destroy(compOnly);

                Assert.That(host != null, Is.True, "Destroy is deferred until the end of the frame");
                Assert.That(Maybe<GameObject>.FromAlive(host).HasValue, Is.True);
                Assert.That(maybeGo.WhereAlive().HasValue, Is.True);
                Assert.That(maybeGo.TryGetAlive(out var sameFrameGo), Is.True);
                Assert.That(sameFrameGo, Is.SameAs(host));
                Assert.That(maybeComp.WhereAlive().HasValue, Is.True);
                Assert.That(maybeTransform.WhereAlive().HasValue, Is.True);
                Assert.That(maybeIface.WhereAlive().HasValue, Is.True);
                Assert.That(maybeObj.WhereAlive().HasValue, Is.True);
                Assert.That(maybeCompOnly.WhereAlive().HasValue, Is.True);

                var pendingAsync = OnALaterFrameMaybe(maybeGo).WhereAlive();

                yield return null;

                // Next frame: Destroy has taken effect.
                Assert.That(host == null, Is.True, "GameObject is destroyed after the frame boundary");
                Assert.That(compOnly == null, Is.True, "Component is destroyed after the frame boundary");

                Assert.That(Maybe<GameObject>.FromAlive(host) == Maybe<GameObject>.None, Is.True);
                Assert.That(maybeGo.WhereAlive() == Maybe<GameObject>.None, Is.True);
                Assert.That(maybeGo.WhereAlive().GetHashCode(), Is.EqualTo(0));
                var outGo = host;
                Assert.That(maybeGo.TryGetAlive(out outGo), Is.False);
                Assert.That(ReferenceEquals(outGo, null), Is.True);

                // Component and Transform seen through a destroyed GameObject.
                Assert.That(maybeComp.WhereAlive() == Maybe<MaybeAliveTestBehaviour>.None, Is.True);
                Assert.That(maybeComp.TryGetAlive(out _), Is.False);
                Assert.That(maybeTransform.WhereAlive() == Maybe<Transform>.None, Is.True);
                Assert.That(maybeTransform.TryGetAlive(out _), Is.False);

                // Interface and object views of the destroyed component.
                Assert.That(maybeIface.WhereAlive() == Maybe<IMaybeAliveTestTarget>.None, Is.True);
                Assert.That(maybeIface.TryGetAlive(out _), Is.False);
                Assert.That(maybeObj.WhereAlive() == Maybe<object>.None, Is.True);
                Assert.That(maybeObj.TryGetAlive(out _), Is.False);

                // Component destroyed on a still-live GameObject.
                Assert.That(maybeCompOnly.WhereAlive() == Maybe<MaybeAliveTestBehaviour>.None, Is.True);
                Assert.That(maybeCompOnly.TryGetAlive(out _), Is.False);
                Assert.That(Maybe<GameObject>.From(hostCompOnly).WhereAlive().HasValue, Is.True);

                // Existing Maybe<T> behavior and equality must not change.
                Assert.That(maybeGo.HasValue, Is.True);
                Assert.That(maybeGo == Maybe<GameObject>.None, Is.False);

                var pendingAwaiter = pendingAsync.GetAwaiter();
                while (!pendingAwaiter.IsCompleted)
                    yield return null;

                Expect.Equal(pendingAwaiter.GetResult(), Maybe<GameObject>.None);
            }
            finally
            {
                if (host != null)
                    Object.DestroyImmediate(host);
                if (hostCompOnly != null)
                    Object.DestroyImmediate(hostCompOnly);
            }
        }

        private static async Awaitable ChainBody()
        {
            var trace = new Trace();
            var source = OnALaterFrame(41);
            Assert.That(source.GetAwaiter().IsCompleted, Is.False, "the source must be pending when the chain is built");

            var result = await source
                .Map(x => x + 1)
                .Bind(x => x % 2 == 0 ? Result<int, string>.Success(x / 2) : Result<int, string>.Failure("odd"))
                .Tap(x => trace.Add("tap", x));

            Expect.Equal(result, Result<int, string>.Success(21));
            Assert.That(trace.ToString(), Is.EqualTo("[tap(21)]"));
        }

        private static async Awaitable RoundTripBody()
        {
            var main = Thread.CurrentThread.ManagedThreadId;
            var background = 0;
            var resumed = 0;

            var result = await Result<int, string>.Success(20).Map(async x =>
            {
                await Awaitable.BackgroundThreadAsync();
                background = Thread.CurrentThread.ManagedThreadId;
                var doubled = x * 2;
                await Awaitable.MainThreadAsync();
                resumed = Thread.CurrentThread.ManagedThreadId;
                return doubled + 2;
            });

            Expect.Equal(result, Result<int, string>.Success(42));
            Assert.That(background, Is.Not.EqualTo(main), "the callback ran on a background thread");
            Assert.That(resumed, Is.EqualTo(main), "the callback came back to the main thread");
            Assert.That(Thread.CurrentThread.ManagedThreadId, Is.EqualTo(main), "the test continues on the main thread");
        }

        private static async Awaitable<Result<int, string>> OnALaterFrame(int value)
        {
            await Awaitable.NextFrameAsync();
            return Result<int, string>.Success(value);
        }

        private static async Awaitable<Maybe<GameObject>> OnALaterFrameMaybe(Maybe<GameObject> value)
        {
            await Awaitable.NextFrameAsync();
            return value;
        }

        /// <summary>Drives an Awaitable from a coroutine: one frame at a time until it completes, then observes it once.</summary>
        private static IEnumerator Run(Awaitable body)
        {
            while (!body.IsCompleted) yield return null;
            body.GetAwaiter().GetResult();
        }
    }
}
#endif
