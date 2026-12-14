#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Bind.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Bind.template
using UnityEngine;
#endif


namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<TNew, E> Bind<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Result<TNew, E>> binder)
        {
#if ENABLE_MONO || ENABLE_IL2CPP
            if (result.IsSuccess)
#else
            // CoreCLR: the state through an accessor that takes the result by value (#197, see Result.IsSuccessOf).
            if (Result<TOriginal, E>.IsSuccessOf(result))
#endif
            {
                // A local copy, not the field itself, goes to the callback: .NET 9 on x64 compiles the field argument into slower code for a large struct value (#98, scenario S3).
                TOriginal value = result._value;
                return binder(value);
            }
            E error = result._error;
            return new Result<TNew, E>(default, false, error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result. The binder gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<TNew, E> Bind<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, Result<TNew, E>> binder)
        {
#if ENABLE_MONO || ENABLE_IL2CPP
            if (result.IsSuccess)
#else
            // CoreCLR: the state through IsSuccessOf, as in the overload above (#197).
            if (Result<TOriginal, E>.IsSuccessOf(result))
#endif
            {
                // A local copy, not the field itself, goes to the callback, as in the overload above (#98).
                TOriginal value = result._value;
                return binder(value, state);
            }
            E error = result._error;
            return new Result<TNew, E>(default, false, error);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Bind.template#Bind
        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
        {
            return ResultExtensions.Bind<TOriginal, TNew, E>(new UniTask<Result<TOriginal, E>>(result), asyncBinder);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<TNew, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Bind(binder);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (!completed) return BindCore<TOriginal, TNew, E>(asyncResult, binder);
            return new UniTask<Result<TNew, E>>(outcome);
        }

        private static async UniTask<Result<TNew, E>> BindCore<TOriginal, TNew, E>(
            UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
#else
        public static async UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? binder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs. A binder's
            // task that is still pending is returned as it is: the caller awaits it, where the async method would await
            // it and pass on what it gives. One that has completed is read here, as that await would read it.
            var completed = false;
            Result<TNew, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    var result = asyncResult.GetAwaiter().GetResult();
                    if (!result.IsSuccess)
                    {
                        outcome = new Result<TNew, E>(default, false, result._error);
                    }
                    else
                    {
                        var bound = asyncBinder(result._value);
                        if (bound.Status == UniTaskStatus.Pending) return bound;
                        outcome = bound.GetAwaiter().GetResult();
                    }

                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (!completed) return BindCore<TOriginal, TNew, E>(asyncResult, asyncBinder);
            return new UniTask<Result<TNew, E>>(outcome);
        }

        private static async UniTask<Result<TNew, E>> BindCore<TOriginal, TNew, E>(
            UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
#else
        public static async UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Binds the value of a successful Result to the Result of an asynchronous binder, which gets <paramref name="state"/>
        /// as its second argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// A failure is returned as it is, and the binder does not run.
        /// </summary>
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, UniTask<Result<TNew, E>>> asyncBinder)
        {
            return ResultExtensions.Bind<TOriginal, TNew, E, TState>(new UniTask<Result<TOriginal, E>>(result), state, asyncBinder);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result. The binder gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, Result<TNew, E>> binder)
        {
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<TNew, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Bind(state, binder);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (completed) return new UniTask<Result<TNew, E>>(outcome);
#endif
            return AsyncCoreUniTask.Then<Result<TOriginal, E>, TState, Func<TOriginal, TState, Result<TNew, E>>, byte, Result<TNew, E>, BindStateStepUniTask<TOriginal, TNew, E, TState>>(
                asyncResult, state, binder, AsyncCoreUniTask.NoExtra);
        }

        private struct BindStateStepUniTask<TOriginal, TNew, E, TState> : AsyncCoreUniTask.IThen<Result<TOriginal, E>, TState, Func<TOriginal, TState, Result<TNew, E>>, byte, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Invoke(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, Result<TNew, E>> binder, byte unused)
            {
                return result.Bind(state, binder);
            }
        }

        /// <summary>
        /// Binds the value of a successful Result to the Result of an asynchronous binder, which gets <paramref name="state"/>
        /// as its second argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// A failure is returned as it is, and the binder does not run.
        /// </summary>
        public static UniTask<Result<TNew, E>> Bind<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, UniTask<Result<TNew, E>>> asyncBinder)
        {
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
            // #82: the synchronous fast path of Bind(UniTask<Result>, asyncBinder) above, with the state (#105). A binder's
            // task that is still pending is returned as it is; one that has completed is read here.
            var completed = false;
            Result<TNew, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    var result = asyncResult.GetAwaiter().GetResult();
                    if (!result.IsSuccess)
                    {
                        outcome = new Result<TNew, E>(default, false, result._error);
                    }
                    else
                    {
                        var bound = asyncBinder(result._value, state);
                        if (bound.Status == UniTaskStatus.Pending) return bound;
                        outcome = bound.GetAwaiter().GetResult();
                    }

                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (completed) return new UniTask<Result<TNew, E>>(outcome);
#endif
            return AsyncCoreUniTask.ThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, UniTask<Result<TNew, E>>>, byte, Result<TNew, E>, Result<TNew, E>, BindStateAsyncStepUniTask<TOriginal, TNew, E, TState>>(
                asyncResult, state, asyncBinder, AsyncCoreUniTask.NoExtra);
        }

        private struct BindStateAsyncStepUniTask<TOriginal, TNew, E, TState> : AsyncCoreUniTask.IThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, UniTask<Result<TNew, E>>>, byte, Result<TNew, E>, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<TOriginal, E> result)
            {
                return result.IsSuccess;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public UniTask<Result<TNew, E>> Start(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, UniTask<Result<TNew, E>>> asyncBinder, byte unused)
            {
                return asyncBinder(result._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Skip(Result<TOriginal, E> result)
            {
                return new Result<TNew, E>(default, false, result._error);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Finish(Result<TOriginal, E> result, byte unused, Result<TNew, E> value)
            {
                return value;
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Bind.template#Bind
        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder)
        {
            return result.IsSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder)
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? binder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result.
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder)
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? await asyncBinder(result._value)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Binds the value of a successful Result to the Result of an asynchronous binder, which gets <paramref name="state"/>
        /// as its second argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// A failure is returned as it is, and the binder does not run.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, Awaitable<Result<TNew, E>>> asyncBinder)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<Result<TNew, E>>>, byte, Result<TNew, E>, Result<TNew, E>, BindStateAsyncStepAwaitable<TOriginal, TNew, E, TState>>(
                default!, false, result, state, asyncBinder, AsyncCoreAwaitable.NoExtra);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result. The binder gets
        /// <paramref name="state"/> as its second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E, TState>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, Result<TNew, E>> binder)
        {
            return AsyncCoreAwaitable.Then<Result<TOriginal, E>, TState, Func<TOriginal, TState, Result<TNew, E>>, byte, Result<TNew, E>, BindStateStepAwaitable<TOriginal, TNew, E, TState>>(
                asyncResult, state, binder, AsyncCoreAwaitable.NoExtra);
        }

        private struct BindStateStepAwaitable<TOriginal, TNew, E, TState> : AsyncCoreAwaitable.IThen<Result<TOriginal, E>, TState, Func<TOriginal, TState, Result<TNew, E>>, byte, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Invoke(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, Result<TNew, E>> binder, byte unused)
            {
                return result.Bind(state, binder);
            }
        }

        /// <summary>
        /// Binds the value of a successful Result to the Result of an asynchronous binder, which gets <paramref name="state"/>
        /// as its second argument: a static lambda can use it, a CancellationToken for example, without capturing it (#105).
        /// A failure is returned as it is, and the binder does not run.
        /// </summary>
        public static Awaitable<Result<TNew, E>> Bind<TOriginal, TNew, E, TState>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, Awaitable<Result<TNew, E>>> asyncBinder)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<Result<TNew, E>>>, byte, Result<TNew, E>, Result<TNew, E>, BindStateAsyncStepAwaitable<TOriginal, TNew, E, TState>>(
                asyncResult, state, asyncBinder, AsyncCoreAwaitable.NoExtra);
        }

        private struct BindStateAsyncStepAwaitable<TOriginal, TNew, E, TState> : AsyncCoreAwaitable.IThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<Result<TNew, E>>>, byte, Result<TNew, E>, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<TOriginal, E> result)
            {
                return result.IsSuccess;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Awaitable<Result<TNew, E>> Start(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, Awaitable<Result<TNew, E>>> asyncBinder, byte unused)
            {
                return asyncBinder(result._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Skip(Result<TOriginal, E> result)
            {
                return new Result<TNew, E>(default, false, result._error);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Finish(Result<TOriginal, E> result, byte unused, Result<TNew, E> value)
            {
                return value;
            }
        }
#endif
    }
}
