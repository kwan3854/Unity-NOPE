#if UNITY_5_3_OR_NEWER && NOPE_UNITASK
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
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
    /// The Unity smoke set of docs/testing/test-architecture.md, section 3, UniTask flavor: what the
    /// deterministic suite cannot show, because it completes every source inline on the test thread.
    /// The tests assert values and threads, never timing. At most ten per flavor; Unity only.
    /// </summary>
    [Category("UnityOnly")]
    public sealed class UniTaskSmokeTests
    {
        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Chain_UniTask_SourceCompletesOnALaterFrame() => UniTask.ToCoroutine(async () =>
        {
            var trace = new Trace();
            var source = OnALaterFrame(41);
            Assert.That(source.Status, Is.EqualTo(UniTaskStatus.Pending), "the source must be pending when the chain is built");

            var result = await source
                .Map(x => x + 1)
                .Bind(x => x % 2 == 0 ? Result<int, string>.Success(x / 2) : Result<int, string>.Failure("odd"))
                .Tap(x => trace.Add("tap", x));

            Expect.Equal(result, Result<int, string>.Success(21));
            Assert.That(trace.ToString(), Is.EqualTo("[tap(21)]"));
        });

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator Continuation_UniTask_RunsOnTheThreadThatCompletesTheSource()
        {
            // A6: the library neither switches thread nor captures a context.
            var main = Thread.CurrentThread.ManagedThreadId;
            var source = new UniTaskCompletionSource<Result<int, string>>();
            var selectorThread = 0;
            var chain = source.Task.Map(x =>
            {
                selectorThread = Thread.CurrentThread.ManagedThreadId;
                return x + 1;
            });

            var completingThread = 0;
            var completer = Task.Run(() =>
            {
                completingThread = Thread.CurrentThread.ManagedThreadId;
                source.TrySetResult(Result<int, string>.Success(1));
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
        public IEnumerator Callback_UniTask_RoundTripToABackgroundThreadAndBack() => UniTask.ToCoroutine(async () =>
        {
            var main = Thread.CurrentThread.ManagedThreadId;
            var background = 0;
            var resumed = 0;

            // The selector's type names the backend: with NOPE_UNITASK and NOPE_AWAITABLE both defined, an untyped
            // async lambda on a plain Result is ambiguous (CS0121, #159; Documentation~/async.md, "Using both defines").
            System.Func<int, UniTask<int>> roundTrip = async x =>
            {
                await UniTask.SwitchToThreadPool();
                background = Thread.CurrentThread.ManagedThreadId;
                var doubled = x * 2;
                await UniTask.SwitchToMainThread();
                resumed = Thread.CurrentThread.ManagedThreadId;
                return doubled + 2;
            };
            var result = await Result<int, string>.Success(20).Map(roundTrip);

            Expect.Equal(result, Result<int, string>.Success(42));
            Assert.That(background, Is.Not.EqualTo(main), "the callback ran on a background thread");
            Assert.That(resumed, Is.EqualTo(main), "the callback came back to the main thread");
            Assert.That(Thread.CurrentThread.ManagedThreadId, Is.EqualTo(main), "the test continues on the main thread");
        });

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator MaybeAlive_UniTask_DestroyIsDeferredUntilNextFrame()
        {
            var host = new GameObject("nope-smoke-destroy-host");
            var hostCompOnly = new GameObject("nope-smoke-destroy-comp");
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

                while (pendingAsync.Status == UniTaskStatus.Pending)
                    yield return null;

                Expect.Equal(pendingAsync.GetAwaiter().GetResult(), Maybe<GameObject>.None);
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
        public IEnumerator MaybeAlive_UniTask_OffMainThreadMatchesUnityNullCheckWithoutSwitchingThreads()
        {
            var main = Thread.CurrentThread.ManagedThreadId;
            var go = new GameObject("nope-smoke-off-main-thread");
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

                // Async WhereAlive does not switch threads (A6): it checks liveness on the completing thread.
                var source = new UniTaskCompletionSource<Maybe<GameObject>>();
                var chain = source.Task.WhereAlive();
                var completingThread = 0;
                var asyncWorker = Task.Run(() =>
                {
                    completingThread = Thread.CurrentThread.ManagedThreadId;
                    source.TrySetResult(maybe);
                });
                while (!asyncWorker.IsCompleted) yield return null;
                asyncWorker.Wait();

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

                // Prove async WhereAlive stays on the completing background thread on every runtime.
                var liveGo = new GameObject("nope-smoke-off-main-thread-live");
                try
                {
                    var liveSource = new UniTaskCompletionSource<Maybe<GameObject>>();
                    var tapThread = 0;
                    var liveChain = liveSource.Task.WhereAlive().Tap(_ => tapThread = Thread.CurrentThread.ManagedThreadId);
                    var liveCompleterThread = 0;
                    var liveWorker = Task.Run(() =>
                    {
                        liveCompleterThread = Thread.CurrentThread.ManagedThreadId;
                        liveSource.TrySetResult(Maybe<GameObject>.From(liveGo));
                    });
                    while (!liveWorker.IsCompleted) yield return null;
                    liveWorker.Wait();

                    var liveAwaiter = liveChain.GetAwaiter();
                    Assert.That(liveAwaiter.IsCompleted, Is.True);
                    Expect.Equal(liveAwaiter.GetResult(), Maybe<GameObject>.From(liveGo));
                    Assert.That(liveCompleterThread, Is.Not.EqualTo(main));
                    Assert.That(tapThread, Is.EqualTo(liveCompleterThread),
                        "async WhereAlive must not switch threads before continuing");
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

        private static async UniTask<Maybe<GameObject>> OnALaterFrameMaybe(Maybe<GameObject> value)
        {
            await UniTask.NextFrame();
            return value;
        }

        private static async UniTask<Result<int, string>> OnALaterFrame(int value)
        {
            await UniTask.NextFrame();
            return Result<int, string>.Success(value);
        }
    }
}
#endif
