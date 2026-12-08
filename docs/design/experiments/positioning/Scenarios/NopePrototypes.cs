// EXPERIMENT ONLY. Prototypes of API shapes proposed for NOPE 2.x, written against the public
// surface of NOPE 1.4.1 so the theses in docs/design/positioning.md can be measured before
// anything is added to the package. Nothing here ships.
#if BENCH_NOPE && BENCH_PROTO
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace PositioningBench
{
    // ---------------------------------------------------------------------------------------------
    // Thesis: state-passing overloads make "zero allocation" true for pipelines that need context.
    // ---------------------------------------------------------------------------------------------
    public static class NopeStateOverloads
    {
        public static Result<T, E> Ensure<T, E, TState>(
            this Result<T, E> result, Func<T, TState, bool> predicate, TState state, E error)
        {
            if (result.IsSuccess && !predicate(result.Value, state))
                return Result<T, E>.Failure(error);
            return result;
        }

        public static Result<TNew, E> Bind<T, TNew, E, TState>(
            this Result<T, E> result, Func<T, TState, Result<TNew, E>> binder, TState state)
        {
            return result.IsSuccess
                ? binder(result.Value, state)
                : Result<TNew, E>.Failure(result.Error);
        }

        public static Result<TNew, E> Map<T, TNew, E, TState>(
            this Result<T, E> result, Func<T, TState, TNew> selector, TState state)
        {
            return result.IsSuccess
                ? Result<TNew, E>.Success(selector(result.Value, state))
                : Result<TNew, E>.Failure(result.Error);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Thesis: delegate-free struct-functor overloads inline on every runtime.
    // ---------------------------------------------------------------------------------------------
    public interface IFunc<in T, out TResult>
    {
        TResult Invoke(T arg);
    }

    public static class NopeStructFunctors
    {
        public static Result<T, E> EnsureF<T, E, TPredicate>(
            this Result<T, E> result, TPredicate predicate, E error)
            where TPredicate : struct, IFunc<T, bool>
        {
            if (result.IsSuccess && !predicate.Invoke(result.Value))
                return Result<T, E>.Failure(error);
            return result;
        }

        public static Result<TNew, E> BindF<T, TNew, E, TBinder>(
            this Result<T, E> result, TBinder binder)
            where TBinder : struct, IFunc<T, Result<TNew, E>>
        {
            return result.IsSuccess
                ? binder.Invoke(result.Value)
                : Result<TNew, E>.Failure(result.Error);
        }

        public static Result<TNew, E> MapF<T, TNew, E, TSelector>(
            this Result<T, E> result, TSelector selector)
            where TSelector : struct, IFunc<T, TNew>
        {
            return result.IsSuccess
                ? Result<TNew, E>.Success(selector.Invoke(result.Value))
                : Result<TNew, E>.Failure(result.Error);
        }

        public static TResult MatchF<T, E, TResult, TOnSuccess, TOnFailure>(
            this Result<T, E> result, TOnSuccess onSuccess, TOnFailure onFailure)
            where TOnSuccess : struct, IFunc<T, TResult>
            where TOnFailure : struct, IFunc<E, TResult>
        {
            return result.IsSuccess ? onSuccess.Invoke(result.Value) : onFailure.Invoke(result.Error);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Thesis: a synchronous fast path removes the async state machine when the source UniTask
    // has already completed (cache hits, already-loaded assets, validation-only steps).
    //
    // Contract kept by NopeFastPath (it is the contract of the async operators of 1.4.1, and what #82
    // requires): an exception thrown by a callback is not thrown by the operator call; it is observed
    // when the returned task is awaited, and an OperationCanceledException becomes a cancelled task
    // (UniTask.FromException does both). NopeFastPathUnguarded leaves the guard out: its callbacks
    // throw straight out of the operator call. It is kept only to show what the guard costs.
    // ---------------------------------------------------------------------------------------------
    public static class NopeFastPath
    {
        public static UniTask<Result<T, E>> EnsureFast<T, E>(
            this UniTask<Result<T, E>> task, Func<T, bool> predicate, E error)
        {
            if (task.Status == UniTaskStatus.Succeeded)
            {
                Result<T, E> result;
                try
                {
                    result = task.GetAwaiter().GetResult().Ensure(predicate, error);
                }
                catch (Exception ex)
                {
                    return UniTask.FromException<Result<T, E>>(ex);
                }
                return new UniTask<Result<T, E>>(result);
            }
            return Await(task, predicate, error);

            static async UniTask<Result<T, E>> Await(UniTask<Result<T, E>> t, Func<T, bool> p, E e)
            {
                return (await t).Ensure(p, e);
            }
        }

        public static UniTask<Result<TNew, E>> BindFast<T, TNew, E>(
            this UniTask<Result<T, E>> task, Func<T, UniTask<Result<TNew, E>>> binder)
        {
            if (task.Status == UniTaskStatus.Succeeded)
            {
                var result = task.GetAwaiter().GetResult();
                if (result.IsFailure)
                    return new UniTask<Result<TNew, E>>(Result<TNew, E>.Failure(result.Error));
                try
                {
                    return binder(result.Value);
                }
                catch (Exception ex)
                {
                    return UniTask.FromException<Result<TNew, E>>(ex);
                }
            }
            return Await(task, binder);

            static async UniTask<Result<TNew, E>> Await(UniTask<Result<T, E>> t, Func<T, UniTask<Result<TNew, E>>> b)
            {
                var result = await t;
                return result.IsSuccess ? await b(result.Value) : Result<TNew, E>.Failure(result.Error);
            }
        }

        public static UniTask<Result<TNew, E>> MapFast<T, TNew, E>(
            this UniTask<Result<T, E>> task, Func<T, TNew> selector)
        {
            if (task.Status == UniTaskStatus.Succeeded)
            {
                Result<TNew, E> result;
                try
                {
                    result = task.GetAwaiter().GetResult().Map(selector);
                }
                catch (Exception ex)
                {
                    return UniTask.FromException<Result<TNew, E>>(ex);
                }
                return new UniTask<Result<TNew, E>>(result);
            }
            return Await(task, selector);

            static async UniTask<Result<TNew, E>> Await(UniTask<Result<T, E>> t, Func<T, TNew> s)
            {
                return (await t).Map(s);
            }
        }

        public static UniTask<TResult> MatchFast<T, E, TResult>(
            this UniTask<Result<T, E>> task, Func<T, TResult> onSuccess, Func<E, TResult> onFailure)
        {
            if (task.Status == UniTaskStatus.Succeeded)
            {
                TResult value;
                try
                {
                    value = task.GetAwaiter().GetResult().Match(onSuccess, onFailure);
                }
                catch (Exception ex)
                {
                    return UniTask.FromException<TResult>(ex);
                }
                return new UniTask<TResult>(value);
            }
            return Await(task, onSuccess, onFailure);

            static async UniTask<TResult> Await(UniTask<Result<T, E>> t, Func<T, TResult> s, Func<E, TResult> f)
            {
                return (await t).Match(s, f);
            }
        }
    }

    /// <summary>
    /// The fast path without the exception guard. NOT a candidate for NOPE: a callback that throws on an
    /// already-completed source throws out of the operator call instead of faulting the returned task.
    /// </summary>
    public static class NopeFastPathUnguarded
    {
        public static UniTask<Result<T, E>> EnsureFastUnguarded<T, E>(
            this UniTask<Result<T, E>> task, Func<T, bool> predicate, E error)
        {
            if (task.Status == UniTaskStatus.Succeeded)
                return new UniTask<Result<T, E>>(task.GetAwaiter().GetResult().Ensure(predicate, error));
            return Await(task, predicate, error);

            static async UniTask<Result<T, E>> Await(UniTask<Result<T, E>> t, Func<T, bool> p, E e)
            {
                return (await t).Ensure(p, e);
            }
        }

        public static UniTask<Result<TNew, E>> BindFastUnguarded<T, TNew, E>(
            this UniTask<Result<T, E>> task, Func<T, UniTask<Result<TNew, E>>> binder)
        {
            if (task.Status == UniTaskStatus.Succeeded)
            {
                var result = task.GetAwaiter().GetResult();
                return result.IsSuccess
                    ? binder(result.Value)
                    : new UniTask<Result<TNew, E>>(Result<TNew, E>.Failure(result.Error));
            }
            return Await(task, binder);

            static async UniTask<Result<TNew, E>> Await(UniTask<Result<T, E>> t, Func<T, UniTask<Result<TNew, E>>> b)
            {
                var result = await t;
                return result.IsSuccess ? await b(result.Value) : Result<TNew, E>.Failure(result.Error);
            }
        }

        public static UniTask<Result<TNew, E>> MapFastUnguarded<T, TNew, E>(
            this UniTask<Result<T, E>> task, Func<T, TNew> selector)
        {
            if (task.Status == UniTaskStatus.Succeeded)
                return new UniTask<Result<TNew, E>>(task.GetAwaiter().GetResult().Map(selector));
            return Await(task, selector);

            static async UniTask<Result<TNew, E>> Await(UniTask<Result<T, E>> t, Func<T, TNew> s)
            {
                return (await t).Map(s);
            }
        }

        public static UniTask<TResult> MatchFastUnguarded<T, E, TResult>(
            this UniTask<Result<T, E>> task, Func<T, TResult> onSuccess, Func<E, TResult> onFailure)
        {
            if (task.Status == UniTaskStatus.Succeeded)
                return new UniTask<TResult>(task.GetAwaiter().GetResult().Match(onSuccess, onFailure));
            return Await(task, onSuccess, onFailure);

            static async UniTask<TResult> Await(UniTask<Result<T, E>> t, Func<T, TResult> s, Func<E, TResult> f)
            {
                return (await t).Match(s, f);
            }
        }
    }
}
#endif
