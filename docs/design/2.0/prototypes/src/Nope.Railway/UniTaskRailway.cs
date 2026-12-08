// NOPE 2.0 synthesis prototype (#121): a slice of the "Railway" direction.
// Five verbs (Map, Bind, Ensure, Tap, Match) in the three async shapes of NOPE 1.x on UniTask, plus state-passing
// (TState) forms of Map and Bind. 22 methods; the full 2.0 matrix would repeat this for every verb and for Awaitable.
// Each method is an `async` method: that is one state machine per method per value-type instantiation on IL2CPP
// (architecture audit A-10).
#nullable enable
using System;
using Cysharp.Threading.Tasks;

namespace NOPE.Railway
{
    public static class UniTaskRailway
    {
        // ---- Map ----
        public static async UniTask<Result<U, E>> Map<T, U, E>(this Result<T, E> result, Func<T, UniTask<U>> selector)
            => result.TryGetValue(out var value, out var error) ? Result.Ok(await selector(value)) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Map<T, U, E>(this UniTask<Result<T, E>> task, Func<T, U> selector)
            => (await task).TryGetValue(out var value, out var error) ? Result.Ok(selector(value)) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Map<T, U, E>(this UniTask<Result<T, E>> task, Func<T, UniTask<U>> selector)
            => (await task).TryGetValue(out var value, out var error) ? Result.Ok(await selector(value)) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Map<T, U, E, TState>(this Result<T, E> result, TState state, Func<TState, T, UniTask<U>> selector)
            => result.TryGetValue(out var value, out var error) ? Result.Ok(await selector(state, value)) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Map<T, U, E, TState>(this UniTask<Result<T, E>> task, TState state, Func<TState, T, U> selector)
            => (await task).TryGetValue(out var value, out var error) ? Result.Ok(selector(state, value)) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Map<T, U, E, TState>(this UniTask<Result<T, E>> task, TState state, Func<TState, T, UniTask<U>> selector)
            => (await task).TryGetValue(out var value, out var error) ? Result.Ok(await selector(state, value)) : Result.Fail(error);

        // ---- Bind ----
        public static async UniTask<Result<U, E>> Bind<T, U, E>(this Result<T, E> result, Func<T, UniTask<Result<U, E>>> binder)
            => result.TryGetValue(out var value, out var error) ? await binder(value) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Bind<T, U, E>(this UniTask<Result<T, E>> task, Func<T, Result<U, E>> binder)
            => (await task).TryGetValue(out var value, out var error) ? binder(value) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Bind<T, U, E>(this UniTask<Result<T, E>> task, Func<T, UniTask<Result<U, E>>> binder)
            => (await task).TryGetValue(out var value, out var error) ? await binder(value) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Bind<T, U, E, TState>(this Result<T, E> result, TState state, Func<TState, T, UniTask<Result<U, E>>> binder)
            => result.TryGetValue(out var value, out var error) ? await binder(state, value) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Bind<T, U, E, TState>(this UniTask<Result<T, E>> task, TState state, Func<TState, T, Result<U, E>> binder)
            => (await task).TryGetValue(out var value, out var error) ? binder(state, value) : Result.Fail(error);

        public static async UniTask<Result<U, E>> Bind<T, U, E, TState>(this UniTask<Result<T, E>> task, TState state, Func<TState, T, UniTask<Result<U, E>>> binder)
            => (await task).TryGetValue(out var value, out var error) ? await binder(state, value) : Result.Fail(error);

        // ---- Ensure ----
        public static async UniTask<Result<T, E>> Ensure<T, E>(this Result<T, E> result, Func<T, UniTask<bool>> predicate, E error)
        {
            if (!result.TryGetValue(out var value)) return result;
            return await predicate(value) ? result : Result.Fail(error);
        }

        public static async UniTask<Result<T, E>> Ensure<T, E>(this UniTask<Result<T, E>> task, Func<T, bool> predicate, E error)
        {
            var result = await task;
            if (!result.TryGetValue(out var value)) return result;
            return predicate(value) ? result : Result.Fail(error);
        }

        public static async UniTask<Result<T, E>> Ensure<T, E>(this UniTask<Result<T, E>> task, Func<T, UniTask<bool>> predicate, E error)
        {
            var result = await task;
            if (!result.TryGetValue(out var value)) return result;
            return await predicate(value) ? result : Result.Fail(error);
        }

        // ---- Tap ----
        public static async UniTask<Result<T, E>> Tap<T, E>(this Result<T, E> result, Func<T, UniTask> action)
        {
            if (result.TryGetValue(out var value)) await action(value);
            return result;
        }

        public static async UniTask<Result<T, E>> Tap<T, E>(this UniTask<Result<T, E>> task, Action<T> action)
        {
            var result = await task;
            if (result.TryGetValue(out var value)) action(value);
            return result;
        }

        public static async UniTask<Result<T, E>> Tap<T, E>(this UniTask<Result<T, E>> task, Func<T, UniTask> action)
        {
            var result = await task;
            if (result.TryGetValue(out var value)) await action(value);
            return result;
        }

        // ---- Match ----
        public static async UniTask<U> Match<T, U, E>(this Result<T, E> result, Func<T, UniTask<U>> onSuccess, Func<E, U> onFailure)
            => result.TryGetValue(out var value, out var error) ? await onSuccess(value) : onFailure(error);

        public static async UniTask<U> Match<T, U, E>(this UniTask<Result<T, E>> task, Func<T, U> onSuccess, Func<E, U> onFailure)
            => (await task).TryGetValue(out var value, out var error) ? onSuccess(value) : onFailure(error);

        public static async UniTask<U> Match<T, U, E>(this UniTask<Result<T, E>> task, Func<T, UniTask<U>> onSuccess, Func<E, U> onFailure)
            => (await task).TryGetValue(out var value, out var error) ? await onSuccess(value) : onFailure(error);

        public static async UniTask<U> Match<T, U, E, TState>(this UniTask<Result<T, E>> task, TState state, Func<TState, T, U> onSuccess, Func<TState, E, U> onFailure)
            => (await task).TryGetValue(out var value, out var error) ? onSuccess(state, value) : onFailure(state, error);
    }
}
