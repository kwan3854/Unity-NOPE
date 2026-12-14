#nullable enable

using System;
using System.Runtime.CompilerServices;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Map.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Map.template
using UnityEngine;
#endif


namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        /// <summary>Maps the value of a successful Result into a new form.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<TNew, E> Map<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, TNew> selector)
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
                return new Result<TNew, E>(selector(value), true, default);
            }
            E error = result._error;
            return new Result<TNew, E>(default, false, error);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form. The selector gets <paramref name="state"/> as its
        /// second argument, so a static lambda can use it without capturing it (#81).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Result<TNew, E> Map<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, TNew> selector)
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
                return new Result<TNew, E>(selector(value, state), true, default);
            }
            E error = result._error;
            return new Result<TNew, E>(default, false, error);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Map.template#Map
        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<TNew>> asyncSelector)
        {
            return ResultExtensions.Map<TOriginal, TNew, E>(new UniTask<Result<TOriginal, E>>(result), asyncSelector);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector)
        {
            // #82, the synchronous fast path of the UniTask task-receiver overloads. When the receiver has already
            // succeeded, the entry takes its result and runs the synchronous operator; otherwise it returns the async
            // method it was before #82 (MapCore). What an async method would do is kept:
            // - an exception of the callback faults the returned task and is never thrown at the call.
            //   UniTask.FromException is what UniTask's method builder returns for an async method that ends with an
            //   exception before it suspends, and it gives an OperationCanceledException as a new instance with the
            //   same token (X7, #78);
            // - only a receiver that succeeded takes the fast path: a pending, faulted or canceled one is awaited by
            //   the core, so its exceptions and its cancellation are what they were;
            // - the receiver is consumed once, by GetResult here or by the core's await. The status check is inside the
            //   try, as the core's await reads it inside its method: a receiver that was already awaited faults the
            //   returned task, as before;
            // - the callback runs where it ran, the same number of times.
            // The try only computes the outcome; the completed task is built after it. A task built and returned inside
            // the try goes out through a local, and the C++ of IL2CPP copies that local with loads that span several
            // smaller stores: on the Unity 6 and Unity 7 IL2CPP players that cost the sync pipeline of
            // docs/design/02-async-architecture.md (A-1) about 10 ns of 70.
            // The same shape is in every overload that has it; the entries that differ say how. The Awaitable overloads
            // have no fast path: an Awaitable has no allocation-free completed task to return, and in Unity whether one
            // has completed depends on the kind of thread that reads it (#82).
            // Where it is compiled: Unity's Mono and IL2CPP (ENABLE_MONO, ENABLE_IL2CPP), and the .NET build that the
            // tests, coverage and mutation testing measure (NOPE_SYNC_FAST_PATH, internal). Everywhere else, CoreCLR
            // included, the #else branch makes the entry the async method itself, as before #82: on CoreCLR the fast path
            // made a pending receiver about 10% slower and a completed one hardly faster, which section 7.3 of
            // docs/design/07-benchmark-methodology.md does not allow. Enabling it there needs numbers that pass 7.3.
            var completed = false;
            Result<TNew, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Map(selector);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (!completed) return MapCore<TOriginal, TNew, E>(asyncResult, selector);
            return new UniTask<Result<TNew, E>>(outcome);
        }

        private static async UniTask<Result<TNew, E>> MapCore<TOriginal, TNew, E>(
            UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector)
#else
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? new Result<TNew, E>(selector(result._value), true, default)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<TNew>> asyncSelector)
        {
            var result = await asyncResult;
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form with an asynchronous selector, which gets
        /// <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for example, without
        /// capturing it (#105). A failure is returned as it is, and the selector does not run.
        /// </summary>
        public static UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
        {
            return ResultExtensions.Map<TOriginal, TNew, E, TState>(new UniTask<Result<TOriginal, E>>(result), state, asyncSelector);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form. The selector gets <paramref name="state"/> as its
        /// second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, TNew> selector)
        {
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs.
            var completed = false;
            Result<TNew, E> outcome = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    outcome = asyncResult.GetAwaiter().GetResult().Map(state, selector);
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (completed) return new UniTask<Result<TNew, E>>(outcome);
#endif
            return AsyncCoreUniTask.Then<Result<TOriginal, E>, TState, Func<TOriginal, TState, TNew>, byte, Result<TNew, E>, MapStateStepUniTask<TOriginal, TNew, E, TState>>(
                asyncResult, state, selector, AsyncCoreUniTask.NoExtra);
        }

        private struct MapStateStepUniTask<TOriginal, TNew, E, TState> : AsyncCoreUniTask.IThen<Result<TOriginal, E>, TState, Func<TOriginal, TState, TNew>, byte, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Invoke(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, TNew> selector, byte unused)
            {
                return result.Map(state, selector);
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form with an asynchronous selector, which gets
        /// <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for example, without
        /// capturing it (#105). A failure is returned as it is, and the selector does not run.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
        {
            return AsyncCoreUniTask.ThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, UniTask<TNew>>, byte, TNew, Result<TNew, E>, MapStateAsyncStepUniTask<TOriginal, TNew, E, TState>>(
                asyncResult, state, asyncSelector, AsyncCoreUniTask.NoExtra);
        }

        private struct MapStateAsyncStepUniTask<TOriginal, TNew, E, TState> : AsyncCoreUniTask.IThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, UniTask<TNew>>, byte, TNew, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<TOriginal, E> result)
            {
                return result.IsSuccess;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public UniTask<TNew> Start(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, UniTask<TNew>> asyncSelector, byte unused)
            {
                return asyncSelector(result._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Skip(Result<TOriginal, E> result)
            {
                return new Result<TNew, E>(default, false, result._error);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Finish(Result<TOriginal, E> result, byte unused, TNew value)
            {
                return new Result<TNew, E>(value, true, default);
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Map.template#Map
        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<TNew>> asyncSelector)
        {
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector)
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? new Result<TNew, E>(selector(result._value), true, default)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<TNew>> asyncSelector)
        {
            var result = await asyncResult;
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form with an asynchronous selector, which gets
        /// <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for example, without
        /// capturing it (#105). A failure is returned as it is, and the selector does not run.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, Awaitable<TNew>> asyncSelector)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<TNew>>, byte, TNew, Result<TNew, E>, MapStateAsyncStepAwaitable<TOriginal, TNew, E, TState>>(
                default!, false, result, state, asyncSelector, AsyncCoreAwaitable.NoExtra);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form. The selector gets <paramref name="state"/> as its
        /// second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, TNew> selector)
        {
            return AsyncCoreAwaitable.Then<Result<TOriginal, E>, TState, Func<TOriginal, TState, TNew>, byte, Result<TNew, E>, MapStateStepAwaitable<TOriginal, TNew, E, TState>>(
                asyncResult, state, selector, AsyncCoreAwaitable.NoExtra);
        }

        private struct MapStateStepAwaitable<TOriginal, TNew, E, TState> : AsyncCoreAwaitable.IThen<Result<TOriginal, E>, TState, Func<TOriginal, TState, TNew>, byte, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Invoke(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, TNew> selector, byte unused)
            {
                return result.Map(state, selector);
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form with an asynchronous selector, which gets
        /// <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for example, without
        /// capturing it (#105). A failure is returned as it is, and the selector does not run.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, Awaitable<TNew>> asyncSelector)
        {
            return AsyncCoreAwaitable.ThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<TNew>>, byte, TNew, Result<TNew, E>, MapStateAsyncStepAwaitable<TOriginal, TNew, E, TState>>(
                asyncResult, state, asyncSelector, AsyncCoreAwaitable.NoExtra);
        }

        private struct MapStateAsyncStepAwaitable<TOriginal, TNew, E, TState> : AsyncCoreAwaitable.IThenAwait<Result<TOriginal, E>, TState, Func<TOriginal, TState, Awaitable<TNew>>, byte, TNew, Result<TNew, E>>
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Runs(Result<TOriginal, E> result)
            {
                return result.IsSuccess;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Awaitable<TNew> Start(Result<TOriginal, E> result, TState state, Func<TOriginal, TState, Awaitable<TNew>> asyncSelector, byte unused)
            {
                return asyncSelector(result._value, state);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Skip(Result<TOriginal, E> result)
            {
                return new Result<TNew, E>(default, false, result._error);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Result<TNew, E> Finish(Result<TOriginal, E> result, byte unused, TNew value)
            {
                return new Result<TNew, E>(value, true, default);
            }
        }
#endif
    }
}
