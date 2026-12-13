#if UNITY_5_3_OR_NEWER && NOPE_AWAITABLE
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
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
    /// The tests assert values and threads, never timing. At most ten per flavor, plus the two thread rules of the
    /// Safe handlers for Awaitable (#99, #196); Unity only.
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
        public IEnumerator SafeHandler_Awaitable_RunsOnTheKindOfThreadThatStartedTheCall()
        {
            // MapSafe and BindSafe with an async callback keep 1.6.0's thread rule for the error handler (#99, review of
            // PR #194): it runs on the kind of thread that called the callback, not on the thread that completes the
            // callback's Awaitable. An AwaitableCompletionSource has no thread affinity, so without that rule the handler
            // would run inline on the completing thread.
            var main = Thread.CurrentThread.ManagedThreadId;
            for (var overload = 0; overload < SafeOverloads.Length; overload++)
            {
                var name = SafeOverloads[overload];
                var selected = new AwaitableCompletionSource<int>();
                var bound = new AwaitableCompletionSource<Result<int, string>>();
                var handlerThread = 0;
                System.Func<System.Exception, string> handler = ex =>
                {
                    handlerThread = Thread.CurrentThread.ManagedThreadId;
                    return ex.Message;
                };

                var call = CallSafe(overload, selected, bound, handler);
                Assert.That(call.GetAwaiter().IsCompleted, Is.False, name + ": the callback's Awaitable is pending");

                var completingThread = 0;
                var failsSelector = overload < 2;
                var completer = Task.Run(() =>
                {
                    completingThread = Thread.CurrentThread.ManagedThreadId;
                    var failure = new System.InvalidOperationException("failed on a worker");
                    if (failsSelector) selected.SetException(failure);
                    else bound.SetException(failure);
                });
                while (!completer.IsCompleted) yield return null;
                completer.Wait();

                // The handler runs when the main thread next runs the posted continuation; [Timeout] bounds the wait.
                var awaiter = call.GetAwaiter();
                while (!awaiter.IsCompleted) yield return null;
                Expect.Equal(awaiter.GetResult(), Result<int, string>.Failure("failed on a worker"));
                Assert.That(completingThread, Is.Not.EqualTo(main), name + ": the callback's Awaitable failed on a worker");
                Assert.That(handlerThread, Is.EqualTo(main), name + ": the handler ran on the main thread, where the call started");
            }

            // The other direction: a call started on a background thread, whose callback's Awaitable the main thread fails.
            var source = new AwaitableCompletionSource<int>();
            var backgroundHandlerThread = 0;
            var startingThread = 0;
            Awaitable<Result<int, string>> backgroundCall = null;
            System.Func<int, Awaitable<int>> selector = _ => source.Awaitable;
            var starter = Task.Run(() =>
            {
                startingThread = Thread.CurrentThread.ManagedThreadId;
                backgroundCall = Result<int, string>.Success(1).MapSafe(selector, ex =>
                {
                    backgroundHandlerThread = Thread.CurrentThread.ManagedThreadId;
                    return ex.Message;
                });
            });
            while (!starter.IsCompleted) yield return null;
            starter.Wait();

            source.SetException(new System.InvalidOperationException("failed on the main thread"));

            // Unity resumes the call on a thread-pool thread (Task.Run), and its Awaitable reports IsCompleted only on a
            // thread of the kind that started it: polled from the main thread it would never complete. So a background
            // thread observes it, for at most 20 s, inside the test's [Timeout].
            var backgroundCompleted = false;
            var backgroundResult = default(Result<int, string>);
            var observer = Task.Run(() =>
            {
                var backgroundAwaiter = backgroundCall.GetAwaiter();
                var waited = System.Diagnostics.Stopwatch.StartNew();
                while (!backgroundAwaiter.IsCompleted && waited.ElapsedMilliseconds < 20000) Thread.Sleep(1);
                backgroundCompleted = backgroundAwaiter.IsCompleted;
                if (backgroundCompleted) backgroundResult = backgroundAwaiter.GetResult();
            });
            while (!observer.IsCompleted) yield return null;
            observer.Wait();
            Assert.That(backgroundCompleted, Is.True, "the call started on a background thread completed, seen from a background thread");
            Expect.Equal(backgroundResult, Result<int, string>.Failure("failed on the main thread"));
            Assert.That(startingThread, Is.Not.EqualTo(main), "the call started on a background thread");
            Assert.That(backgroundHandlerThread, Is.Not.EqualTo(0).And.Not.EqualTo(main),
                "the handler ran on a background thread, where the call started, not on the main thread that failed the callback");
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator TapSafeAndOfHandler_Awaitable_RunsOnTheThreadThatCompletesTheCallback()
        {
            // #196 kept two thread rules (option 1; behavior-contract.md, A6a). TapSafe with an async action and
            // Result.Of await the callback's Awaitable inside their own try, with no async method in between, so the
            // handler runs where that Awaitable resumes the call. An AwaitableCompletionSource has no thread affinity:
            // it resumes it inline, on the thread that completes it. MapSafe and BindSafe differ (the test above).
            var main = Thread.CurrentThread.ManagedThreadId;
            for (var overload = 0; overload < TapSafeAndOfOverloads.Length; overload++)
            {
                var name = TapSafeAndOfOverloads[overload];
                var acted = new AwaitableCompletionSource();
                var produced = new AwaitableCompletionSource<int>();
                var handlerThread = 0;
                System.Func<System.Exception, string> handler = ex =>
                {
                    handlerThread = Thread.CurrentThread.ManagedThreadId;
                    return ex.Message;
                };

                var call = CallTapSafeOrOf(overload, acted, produced, handler);
                Assert.That(call.GetAwaiter().IsCompleted, Is.False, name + ": the callback's Awaitable is pending");
                var observed = AwaitAndRecordTheThread(call);

                var completingThread = 0;
                var failsTheAction = overload < 4;
                var completer = Task.Run(() =>
                {
                    completingThread = Thread.CurrentThread.ManagedThreadId;
                    var failure = new System.InvalidOperationException("failed on a worker");
                    if (failsTheAction) acted.SetException(failure);
                    else produced.SetException(failure);
                });

                // Block, do not yield: the main thread runs nothing while it waits here, so a handler that has run when
                // the wait ends ran on the worker.
                Assert.That(completer.Wait(20000), Is.True, name + ": the worker failed the callback's Awaitable");
                Assert.That(completingThread, Is.Not.EqualTo(main), name + ": the callback's Awaitable failed on a worker");
                Assert.That(handlerThread, Is.EqualTo(completingThread),
                    name + ": the handler ran on the worker that failed the callback's Awaitable, before the main thread ran again");

                // The call is an async Awaitable method started on the main thread, so the code that awaits it still
                // resumes there: Unity posted that continuation to the main thread.
                var awaiter = observed.GetAwaiter();
                while (!awaiter.IsCompleted) yield return null;
                var (result, resumedOn) = awaiter.GetResult();
                Expect.Equal(result, Result<int, string>.Failure("failed on a worker"));
                Assert.That(resumedOn, Is.EqualTo(main), name + ": the code after the await resumed on the main thread");
            }
        }

        private static readonly string[] SafeOverloads =
        {
            "MapSafe(Result, Func<T, Awaitable<TNew>>)",
            "MapSafe(Awaitable<Result>, Func<T, Awaitable<TNew>>)",
            "BindSafe(Result, Func<T, Awaitable<Result>>)",
            "BindSafe(Awaitable<Result>, Func<T, Awaitable<Result>>)",
        };

        private static readonly string[] TapSafeAndOfOverloads =
        {
            "TapSafe(Result, Func<T, Awaitable>)",
            "TapSafe(Awaitable<Result>, Func<T, Awaitable>)",
            "TapSafe(Result, Func<Awaitable>)",
            "TapSafe(Awaitable<Result>, Func<Awaitable>)",
            "Result.Of(Func<Awaitable<T>>)",
        };

        private static Awaitable<Result<int, string>> CallTapSafeOrOf(
            int overload,
            AwaitableCompletionSource acted,
            AwaitableCompletionSource<int> produced,
            System.Func<System.Exception, string> handler)
        {
            System.Func<int, Awaitable> actionWithValue = _ => acted.Awaitable;
            System.Func<Awaitable> action = () => acted.Awaitable;
            System.Func<Awaitable<int>> producer = () => produced.Awaitable;
            var receiver = new AwaitableCompletionSource<Result<int, string>>();
            receiver.SetResult(Result<int, string>.Success(1));
            switch (overload)
            {
                case 0: return Result<int, string>.Success(1).TapSafe(actionWithValue, handler);
                case 1: return receiver.Awaitable.TapSafe(actionWithValue, handler);
                case 2: return Result<int, string>.Success(1).TapSafe(action, handler);
                case 3: return receiver.Awaitable.TapSafe(action, handler);
                default: return Result.Of(producer, handler);
            }
        }

        private static async Awaitable<(Result<int, string> Outcome, int ResumedOn)> AwaitAndRecordTheThread(
            Awaitable<Result<int, string>> call)
        {
            var result = await call;
            return (result, Thread.CurrentThread.ManagedThreadId);
        }

        private static Awaitable<Result<int, string>> CallSafe(
            int overload,
            AwaitableCompletionSource<int> selected,
            AwaitableCompletionSource<Result<int, string>> bound,
            System.Func<System.Exception, string> handler)
        {
            System.Func<int, Awaitable<int>> selector = _ => selected.Awaitable;
            System.Func<int, Awaitable<Result<int, string>>> binder = _ => bound.Awaitable;
            var receiver = new AwaitableCompletionSource<Result<int, string>>();
            receiver.SetResult(Result<int, string>.Success(1));
            switch (overload)
            {
                case 0: return Result<int, string>.Success(1).MapSafe(selector, handler);
                case 1: return receiver.Awaitable.MapSafe(selector, handler);
                case 2: return Result<int, string>.Success(1).BindSafe(binder, handler);
                default: return receiver.Awaitable.BindSafe(binder, handler);
            }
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

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator MaybeAlive_Awaitable_OffMainThreadMatchesUnityNullCheckWithoutSwitchingThreads()
        {
            var main = Thread.CurrentThread.ManagedThreadId;
            var go = new GameObject("nope-smoke-off-main-thread-awaitable");
            try
            {
                var maybe = Maybe<GameObject>.From(go);
                Object.DestroyImmediate(go);

                var bgThread = 0;
                System.Exception unityDirectEx = null;
                var unityDirectNull = false;
                System.Exception fromAliveEx = null;
                Maybe<GameObject> fromAliveResult = default;
                System.Exception whereAliveEx = null;
                Maybe<GameObject> whereAliveResult = default;
                System.Exception tryGetAliveEx = null;
                var tryGetAliveResult = true;

                var syncWorker = Task.Run(() =>
                {
                    bgThread = Thread.CurrentThread.ManagedThreadId;
                    try { unityDirectNull = go == null; }
                    catch (System.Exception ex) { unityDirectEx = ex; }

                    try { fromAliveResult = Maybe<GameObject>.FromAlive(go); }
                    catch (System.Exception ex) { fromAliveEx = ex; }

                    try { whereAliveResult = maybe.WhereAlive(); }
                    catch (System.Exception ex) { whereAliveEx = ex; }

                    try { tryGetAliveResult = maybe.TryGetAlive(out _); }
                    catch (System.Exception ex) { tryGetAliveEx = ex; }
                });
                while (!syncWorker.IsCompleted) yield return null;
                syncWorker.Wait();

                Assert.That(bgThread, Is.Not.EqualTo(main), "sync probe must run off the main thread");

                // Async WhereAlive does not switch threads (A6): an AwaitableCompletionSource resumes the code after
                // its await inline on the thread that completes it, so the check runs on the worker. The main thread
                // blocks instead of yielding (#160): no continuation posted to it can run before IsCompleted is read.
                var source = new AwaitableCompletionSource<Maybe<GameObject>>();
                var chain = source.Awaitable.WhereAlive();
                var completingThread = 0;
                var asyncWorker = Task.Run(() =>
                {
                    completingThread = Thread.CurrentThread.ManagedThreadId;
                    source.SetResult(maybe);
                });
                Assert.That(asyncWorker.Wait(10000), Is.True, "worker finished while the main thread was blocked");

                Assert.That(completingThread, Is.Not.EqualTo(main), "async source must complete off the main thread");
                var awaiter = chain.GetAwaiter();
                Assert.That(awaiter.IsCompleted, Is.True, "WhereAlive completed when its source did");

                System.Exception asyncWhereAliveEx = null;
                Maybe<GameObject> asyncWhereAliveResult = default;
                try { asyncWhereAliveResult = awaiter.GetResult(); }
                catch (System.Exception ex) { asyncWhereAliveEx = ex; }

#if UNITY_EDITOR && UNITY_6000_0 && !UNITY_6000_1_OR_NEWER
                Assert.That(unityDirectEx, Is.InstanceOf<System.InvalidOperationException>(),
                    "Unity 6000.0 Editor Object == null throws InvalidOperationException off the main thread");
#endif

                if (unityDirectEx != null)
                {
                    Assert.That(fromAliveEx, Is.InstanceOf(unityDirectEx.GetType()));
                    Assert.That(whereAliveEx, Is.InstanceOf(unityDirectEx.GetType()));
                    Assert.That(tryGetAliveEx, Is.InstanceOf(unityDirectEx.GetType()));
                    Assert.That(asyncWhereAliveEx, Is.InstanceOf(unityDirectEx.GetType()),
                        "async WhereAlive must not switch threads or swallow Unity's main-thread exception");
                }
                else
                {
                    Assert.That(unityDirectNull, Is.True);
                    Assert.That(fromAliveEx, Is.Null);
                    Assert.That(whereAliveEx, Is.Null);
                    Assert.That(tryGetAliveEx, Is.Null);
                    Assert.That(asyncWhereAliveEx, Is.Null);
                    Expect.Equal(fromAliveResult, Maybe<GameObject>.None);
                    Expect.Equal(whereAliveResult, Maybe<GameObject>.None);
                    Assert.That(tryGetAliveResult, Is.False);
                    Expect.Equal(asyncWhereAliveResult, Maybe<GameObject>.None);
                }

                // Prove async WhereAlive runs its own check inline on the completing background thread
                // without waiting for the main thread (AwaitableCompletionSource has no thread affinity): the main
                // thread is blocked until the worker has finished, so a check moved to the main thread cannot complete.
                var liveGo = new GameObject("nope-smoke-off-main-thread-live-awaitable");
                try
                {
                    var liveSource = new AwaitableCompletionSource<Maybe<GameObject>>();
                    var liveChain = liveSource.Awaitable.WhereAlive();
                    var liveCompleterThread = 0;
                    var liveWorker = Task.Run(() =>
                    {
                        liveCompleterThread = Thread.CurrentThread.ManagedThreadId;
                        liveSource.SetResult(Maybe<GameObject>.From(liveGo));
                    });
                    Assert.That(liveWorker.Wait(10000), Is.True, "worker finished while the main thread was blocked");

                    var liveAwaiter = liveChain.GetAwaiter();
                    Assert.That(liveAwaiter.IsCompleted, Is.True,
                        "async WhereAlive completes inline on the completing background thread");
                    Expect.Equal(liveAwaiter.GetResult(), Maybe<GameObject>.From(liveGo));
                    Assert.That(liveCompleterThread, Is.Not.EqualTo(main));
                }
                finally
                {
                    if (liveGo != null)
                        Object.DestroyImmediate(liveGo);
                }
            }
            finally
            {
                if (go != null)
                    Object.DestroyImmediate(go);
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

            // The selector's type names the backend: with NOPE_UNITASK and NOPE_AWAITABLE both defined, an untyped
            // async lambda on a plain Result is ambiguous (CS0121, #159; Documentation~/async.md, "Using both defines").
            System.Func<int, Awaitable<int>> roundTrip = async x =>
            {
                await Awaitable.BackgroundThreadAsync();
                background = Thread.CurrentThread.ManagedThreadId;
                var doubled = x * 2;
                await Awaitable.MainThreadAsync();
                resumed = Thread.CurrentThread.ManagedThreadId;
                return doubled + 2;
            };
            var result = await Result<int, string>.Success(20).Map(roundTrip);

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
