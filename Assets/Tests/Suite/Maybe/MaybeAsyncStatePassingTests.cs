#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// The asynchronous state overloads of Maybe (#238): Map, Bind, Tap and Match with a state and an asynchronous
    /// callback, on a plain receiver and on a task receiver. The drivers compare each with the synchronous state
    /// overload (#81) for every state of the receiver and of the callback (A1 to A6, X7). The callback is the state,
    /// and a static lambda reaches it through its last argument: an overload that does not pass the state, or passes
    /// default, calls null and fails every case. Each call also pins its binding: a lambda that returns a task binds
    /// the asynchronous overload, as the delegate types of the driver require. There is no state overload with a task
    /// receiver and a synchronous callback yet, and Match has none that mixes a synchronous and an asynchronous
    /// callback: those shapes of the drivers call the asynchronous overload with the synchronous callback wrapped in a
    /// completed task, inside the lambda, so that what it throws is thrown where the library calls it.
    /// </summary>
    public sealed class MaybeAsyncStatePassingTests
    {
        private static readonly Maybe<int>[] Receivers = { Maybe<int>.From(3), Maybe<int>.From(0), Maybe<int>.None };

        private static Maybe<int> Binder(int x) => x > 0 ? Maybe<int>.From(x * 2 + 1) : Maybe<int>.None;

#if NOPE_UNITASK
        [Test]
        public void MapState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            UniTaskEquivalence.Unary<Maybe<int>, int, int, Maybe<int>>(
                "Maybe.Map with a state", Receivers, x => x * 2 + 1,
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => UniTask.FromResult(g(x))),
                (t, f) => t.Map(f, static (x, g) => g(x)));
        }

        /// <summary>A selector whose task gives null makes None, as Maybe.From does in the synchronous Map.</summary>
        [Test]
        public void MapState_UniTask_ANullFromTheSelector_IsNone_Issue238()
        {
            UniTaskEquivalence.Unary<Maybe<int>, int, string, Maybe<string>>(
                "Maybe.Map with a state, the selector returns null for 0", Receivers, x => x == 0 ? null : "v" + x,
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => UniTask.FromResult(g(x))),
                (t, f) => t.Map(f, static (x, g) => g(x)));
        }

        [Test]
        public void BindState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            UniTaskEquivalence.Unary<Maybe<int>, int, Maybe<int>, Maybe<int>>(
                "Maybe.Bind with a state", Receivers, Binder,
                (m, f) => m.Bind(f, static (x, g) => g(x)),
                (m, f) => m.Bind(f, static (x, g) => g(x)),
                (t, f) => t.Bind(f, static (x, g) => UniTask.FromResult(g(x))),
                (t, f) => t.Bind(f, static (x, g) => g(x)));
        }

        [Test]
        public void TapState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            UniTaskEquivalence.UnaryAction<Maybe<int>, int, Maybe<int>>(
                "Maybe.Tap with a state", Receivers,
                (m, a) => m.Tap(a, static (x, g) => g(x)),
                (m, a) => m.Tap(a, static (x, g) => g(x)),
                (t, a) => t.Tap(a, static (x, g) =>
                {
                    g(x);
                    return UniTask.CompletedTask;
                }),
                (t, a) => t.Tap(a, static (x, g) => g(x)));
        }

        [Test]
        public void MatchState_UniTask_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            UniTaskEquivalence.Binary<Maybe<int>, int, int>(
                "Maybe.Match with a state", Receivers, x => x * 10, () => -1,
                (m, f, g) => m.Match((f, g), static (x, s) => s.f(x), static s => s.g()),
                (m, f, g) => m.Match((f, g), static (x, s) => s.f(x), static s => s.g()),
                (m, f, g) => m.Match((f, g), static (x, s) => s.f(x), static s => UniTask.FromResult(s.g())),
                (m, f, g) => m.Match((f, g), static (x, s) => UniTask.FromResult(s.f(x)), static s => s.g()),
                (t, f, g) => t.Match((f, g), static (x, s) => UniTask.FromResult(s.f(x)), static s => UniTask.FromResult(s.g())),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static s => s.g()),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static s => UniTask.FromResult(s.g())),
                (t, f, g) => t.Match((f, g), static (x, s) => UniTask.FromResult(s.f(x)), static s => s.g()));
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        public void MapState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            AwaitableEquivalence.Unary<Maybe<int>, int, int, Maybe<int>>(
                "Maybe.Map with a state", Receivers, x => x * 2 + 1,
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => ManualAwaitable<int>.Completed(g(x))),
                (t, f) => t.Map(f, static (x, g) => g(x)));
        }

        /// <summary>A selector whose task gives null makes None, as Maybe.From does in the synchronous Map.</summary>
        [Test]
        public void MapState_Awaitable_ANullFromTheSelector_IsNone_Issue238()
        {
            AwaitableEquivalence.Unary<Maybe<int>, int, string, Maybe<string>>(
                "Maybe.Map with a state, the selector returns null for 0", Receivers, x => x == 0 ? null : "v" + x,
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (m, f) => m.Map(f, static (x, g) => g(x)),
                (t, f) => t.Map(f, static (x, g) => ManualAwaitable<string>.Completed(g(x))),
                (t, f) => t.Map(f, static (x, g) => g(x)));
        }

        [Test]
        public void BindState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            AwaitableEquivalence.Unary<Maybe<int>, int, Maybe<int>, Maybe<int>>(
                "Maybe.Bind with a state", Receivers, Binder,
                (m, f) => m.Bind(f, static (x, g) => g(x)),
                (m, f) => m.Bind(f, static (x, g) => g(x)),
                (t, f) => t.Bind(f, static (x, g) => ManualAwaitable<Maybe<int>>.Completed(g(x))),
                (t, f) => t.Bind(f, static (x, g) => g(x)));
        }

        [Test]
        public void TapState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            AwaitableEquivalence.UnaryAction<Maybe<int>, int, Maybe<int>>(
                "Maybe.Tap with a state", Receivers,
                (m, a) => m.Tap(a, static (x, g) => g(x)),
                (m, a) => m.Tap(a, static (x, g) => g(x)),
                (t, a) => t.Tap(a, static (x, g) =>
                {
                    g(x);
                    return ManualAwaitable.Completed();
                }),
                (t, a) => t.Tap(a, static (x, g) => g(x)));
        }

        [Test]
        public void MatchState_Awaitable_SyncEqualsAsync_ForEveryShapeAndInputState_Issue238()
        {
            AwaitableEquivalence.Binary<Maybe<int>, int, int>(
                "Maybe.Match with a state", Receivers, x => x * 10, () => -1,
                (m, f, g) => m.Match((f, g), static (x, s) => s.f(x), static s => s.g()),
                (m, f, g) => m.Match((f, g), static (x, s) => s.f(x), static s => s.g()),
                (m, f, g) => m.Match((f, g), static (x, s) => s.f(x), static s => ManualAwaitable<int>.Completed(s.g())),
                (m, f, g) => m.Match((f, g), static (x, s) => ManualAwaitable<int>.Completed(s.f(x)), static s => s.g()),
                (t, f, g) => t.Match((f, g), static (x, s) => ManualAwaitable<int>.Completed(s.f(x)), static s => ManualAwaitable<int>.Completed(s.g())),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static s => s.g()),
                (t, f, g) => t.Match((f, g), static (x, s) => s.f(x), static s => ManualAwaitable<int>.Completed(s.g())),
                (t, f, g) => t.Match((f, g), static (x, s) => ManualAwaitable<int>.Completed(s.f(x)), static s => s.g()));
        }
#endif
    }
}
