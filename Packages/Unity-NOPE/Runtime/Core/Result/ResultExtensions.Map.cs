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
            if (result.IsSuccess)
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
            if (result.IsSuccess)
            {
                // A local copy, not the field itself, goes to the callback, as in the overload above (#98).
                TOriginal value = result._value;
                return new Result<TNew, E>(selector(value, state), true, default);
            }
            E error = result._error;
            return new Result<TNew, E>(default, false, error);
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Map.template
        /// <summary>Maps the value of a successful Result into a new form.</summary>
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<TNew>> asyncSelector)
        {
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value);
            return new Result<TNew, E>(newVal, true, default);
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

            if (!completed) return MapCore(asyncResult, selector);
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
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
        {
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value, state);
            return new Result<TNew, E>(newVal, true, default);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form. The selector gets <paramref name="state"/> as its
        /// second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, TNew> selector)
        {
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

            if (!completed) return MapCore(asyncResult, state, selector);
            return new UniTask<Result<TNew, E>>(outcome);
        }

        private static async UniTask<Result<TNew, E>> MapCore<TOriginal, TNew, E, TState>(
            UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, TNew> selector)
#else
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, TNew> selector)
#endif
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? new Result<TNew, E>(selector(result._value, state), true, default)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form with an asynchronous selector, which gets
        /// <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for example, without
        /// capturing it (#105). A failure is returned as it is, and the selector does not run.
        /// </summary>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
        {
            // #82's fast path, forwarded (#105). When the receiver has already succeeded, the entry takes its value and
            // returns the overload of the same name with a plain receiver, Map(result, state, asyncSelector): an async
            // method that awaits the selector's task where MapCore would, so the returned task, the exceptions (X7) and
            // the callback's thread are MapCore's. A receiver that has not succeeded goes to MapCore, as in #82. The
            // other overloads with a task receiver and an asynchronous callback with a state forward the same way, except
            // Bind, which returns its binder's task as Bind(UniTask<Result>, asyncBinder) does.
            var completed = false;
            Result<TOriginal, E> received = default;
            try
            {
                if (asyncResult.Status == UniTaskStatus.Succeeded)
                {
                    received = asyncResult.GetAwaiter().GetResult();
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (!completed) return MapCore(asyncResult, state, asyncSelector);
            return received.Map(state, asyncSelector);
        }

        private static async UniTask<Result<TNew, E>> MapCore<TOriginal, TNew, E, TState>(
            UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
#else
        public static async UniTask<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, UniTask<TNew>> asyncSelector)
#endif
        {
            var result = await asyncResult;
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value, state);
            return new Result<TNew, E>(newVal, true, default);
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.Map.template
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
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Result<TOriginal, E> result,
            TState state,
            Func<TOriginal, TState, Awaitable<TNew>> asyncSelector)
        {
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value, state);
            return new Result<TNew, E>(newVal, true, default);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form. The selector gets <paramref name="state"/> as its
        /// second argument, so a static lambda can use it without capturing it (#212).
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, TNew> selector)
        {
            var result = await asyncResult;
            return result.IsSuccess
                ? new Result<TNew, E>(selector(result._value, state), true, default)
                : new Result<TNew, E>(default, false, result._error);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form with an asynchronous selector, which gets
        /// <paramref name="state"/> as its second argument: a static lambda can use it, a CancellationToken for example, without
        /// capturing it (#105). A failure is returned as it is, and the selector does not run.
        /// </summary>
        public static async Awaitable<Result<TNew, E>> Map<TOriginal, TNew, E, TState>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            TState state,
            Func<TOriginal, TState, Awaitable<TNew>> asyncSelector)
        {
            var result = await asyncResult;
            if (!result.IsSuccess)
                return new Result<TNew, E>(default, false, result._error);

            var newVal = await asyncSelector(result._value, state);
            return new Result<TNew, E>(newVal, true, default);
        }
#endif
    }
}
