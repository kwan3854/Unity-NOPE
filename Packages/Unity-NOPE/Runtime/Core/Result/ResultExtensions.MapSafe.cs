#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapSafe.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapSafe.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        // MapSafe and BindSafe call the callback inside a try of their own (#99): no closure, no delegate, and one
        // nested async method only, AwaitWhereStarted below, which the Awaitable of an async callback of the Awaitable
        // flavor goes through to keep 1.6.0's thread rule for the handler. Before #99 they passed a lambda to Result.Of, and the
        // asynchronous overloads ran the callback in an async lambda; the UniTask overloads keep what that lambda did
        // to a failure that ended it before anything was pending (FailedBeforeSuspension below, X7 of
        // docs/testing/behavior-contract.md, #78).

        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static Result<TNew, E> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler)
        {
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(selector(result._value), true, default);
            }
            catch (Exception ex)
            {
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form, as MapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the selector is rethrown and <paramref name="errorHandler"/>
        /// does not run; every other exception becomes Failure(errorHandler(ex)). With
        /// <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without a policy.
        /// </summary>
        /// <returns>A new Result containing the mapped value or an error if an exception occurred.</returns>
        public static Result<TNew, E> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(selector(result._value), true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapSafe.template#MapSafe
        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.MapSafe<TOriginal, TNew, E>(new UniTask<Result<TOriginal, E>>(result), asyncSelector, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form, as MapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the selector, thrown or as the end of its task, is not handed
        /// to <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the mapped value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            return ResultExtensions.MapSafe<TOriginal, TNew, E>(new UniTask<Result<TOriginal, E>>(result), asyncSelector, errorHandler, policy);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.MapSafe<TOriginal, TNew, E>(asyncResult, selector, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form, as MapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the selector, thrown or as the end of its task, is not handed
        /// to <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the mapped value or an error if an exception occurred.</returns>
        public static async UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(selector(result._value), true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.MapSafe<TOriginal, TNew, E>(asyncResult, asyncSelector, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form, as MapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the selector, thrown or as the end of its task, is not handed
        /// to <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the mapped value or an error if an exception occurred.</returns>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            // #82: the synchronous fast path, see Map(UniTask<Result>, selector) in ResultExtensions.Map.cs. With a
            // receiver that has already succeeded, this is MapSafeCore after its await, without the state machine while
            // nothing is pending. A failure of the selector before its task is pending goes through
            // FailedBeforeSuspension, as there; an exception that leaves it (the handler's, converted, or a
            // cancellation that the policy propagates) ends the task through the outer catch, as the builder of
            // MapSafeCore ends it. A selector's task that is still pending is awaited by AwaitSelected, where
            // MapSafeCore would await it.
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
                        UniTask<TNew> task = default;
                        var pending = false;
                        try
                        {
                            task = asyncSelector(result._value);
                            var awaiter = task.GetAwaiter();
                            pending = !awaiter.IsCompleted;
                            if (!pending) outcome = new Result<TNew, E>(awaiter.GetResult(), true, default);
                        }
                        catch (Exception ex)
                        {
                            if (policy.Propagates(ex)) throw;
                            outcome = FailedBeforeSuspension<TNew, E>(ex, errorHandler);
                        }

                        if (pending) return AwaitSelected(task, errorHandler, policy);
                    }

                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (!completed) return MapSafeCore<TOriginal, TNew, E>(asyncResult, asyncSelector, errorHandler, policy);
            return new UniTask<Result<TNew, E>>(outcome);
        }

        private static async UniTask<Result<TNew, E>> MapSafeCore<TOriginal, TNew, E>(
            UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
#else
        public static async UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
#endif
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            UniTask<TNew> task;
            try
            {
                task = asyncSelector(result._value);
                var awaiter = task.GetAwaiter();
                if (awaiter.IsCompleted) return new Result<TNew, E>(awaiter.GetResult(), true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return FailedBeforeSuspension<TNew, E>(ex, errorHandler);
            }

            try
            {
                return new Result<TNew, E>(await task, true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        /// <summary>
        /// The end of MapSafeCore when the selector's task is pending (#82): awaits it, and hands its failure to the
        /// handler, or lets a cancellation leave when the policy propagates it (#106). It suspends at that await as
        /// MapSafeCore does, so an exception of the handler, or that cancellation, leaves as the thrown instance.
        /// </summary>
        private static async UniTask<Result<TNew, E>> AwaitSelected<TNew, E>(UniTask<TNew> task, Func<Exception, E> errorHandler, CatchPolicy policy)
        {
            try
            {
                return new Result<TNew, E>(await task, true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// The end of BindSafeCore when the binder's task is pending (#82): awaits it, and hands its failure to the
        /// handler, or lets a cancellation leave when the policy propagates it (#106). It suspends at that await as
        /// BindSafeCore does, so an exception of the handler, or that cancellation, leaves as the thrown instance.
        /// </summary>
        private static async UniTask<Result<TNew, E>> AwaitBound<TNew, E>(UniTask<Result<TNew, E>> task, Func<Exception, E> errorHandler, CatchPolicy policy)
        {
            try
            {
                return await task;
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

#endif
        /// <summary>
        /// The failure of an async callback of MapSafe or BindSafe that ended before anything was pending: it threw before
        /// it returned its task, or its task had already failed. Before #99 the callback ran in an async lambda that
        /// Result.Of awaited, and UniTask returns <c>UniTask.FromException(ex)</c> for an async method that ends with an
        /// exception before it suspends. So the handler receives what awaiting that task throws, and an exception of the
        /// handler leaves as awaiting <c>UniTask.FromException</c> throws it, as it left Result.Of. FromException keeps every
        /// exception except an OperationCanceledException, which comes out as a new instance with the same token
        /// (X7 of docs/testing/behavior-contract.md, #78). So only a cancellation goes through FromException here (#286): any
        /// other exception comes out of it as the same instance, and its capture and rethrow only added frames to that
        /// instance's stack trace, without bound on IL2CPP when a callback throws one instance on every call. Any other
        /// exception of the handler leaves as it was thrown, and the caller's task faults with it as before: the caller's
        /// method builder, or its own FromException, captures it once. Only failures take this path. GetResult on such a
        /// task always throws: the two <c>return</c> statements that call it never return.
        /// </summary>
        private static Result<TNew, E> FailedBeforeSuspension<TNew, E>(Exception exception, Func<Exception, E> errorHandler)
        {
            if (exception is OperationCanceledException)
            {
                try
                {
                    return UniTask.FromException<Result<TNew, E>>(exception).GetAwaiter().GetResult();
                }
                catch (Exception rethrown)
                {
                    exception = rethrown;
                }
            }

            try
            {
                return new Result<TNew, E>(default, false, errorHandler(exception));
            }
            catch (OperationCanceledException handlerCancellation)
            {
                return UniTask.FromException<Result<TNew, E>>(handlerCancellation).GetAwaiter().GetResult();
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.MapSafe.template#MapSafe
        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.MapSafe<TOriginal, TNew, E>(result, asyncSelector, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form, as MapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the selector, thrown or as the end of its task, is not handed
        /// to <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the mapped value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<TNew>> asyncSelector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(await AwaitWhereStarted(asyncSelector(result._value)), true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.MapSafe<TOriginal, TNew, E>(asyncResult, selector, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form, as MapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the selector, thrown or as the end of its task, is not handed
        /// to <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the mapped value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(selector(result._value), true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.MapSafe<TOriginal, TNew, E>(asyncResult, asyncSelector, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form, as MapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the selector, thrown or as the end of its task, is not handed
        /// to <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the mapped value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<TNew>> asyncSelector,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(await AwaitWhereStarted(asyncSelector(result._value)), true, default);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Awaits the Awaitable that the async callback of MapSafe or BindSafe returned in an async method of its own, so
        /// that the error handler runs on the kind of thread that called the callback, as in 1.6.0, whichever thread
        /// completes the callback's Awaitable. With a Result receiver, or an Awaitable&lt;Result&gt; receiver that has
        /// already completed, that is the kind of thread that started the call; with a pending Awaitable&lt;Result&gt;
        /// receiver it is the kind of thread on which the receiver resumed the call. Unity posts the continuation of an
        /// async Awaitable method back to the kind of thread (main or background) that started it, and an Awaitable of an
        /// AwaitableCompletionSource has no such rule: its continuation runs on the thread that completes it. Until 1.6.0
        /// the callback ran in an async lambda that Result.Of awaited; this method keeps that boundary without the
        /// closure, the delegate and Result.Of (#99, review of #194). The operator calls the callback itself, inside its
        /// try, and this method starts at once on the same thread: a callback that throws before it returns its Awaitable
        /// reaches the handler as it was thrown, on that thread, without the capture and rethrow of this method's builder,
        /// which added frames to the stack trace of an instance thrown on every call, without bound on IL2CPP (#286). An
        /// async Awaitable method keeps the exception it ends with, so the handler receives the instance the callback's
        /// Awaitable failed with, as before (X7 does not apply to Awaitable, #78).
        /// </summary>
        private static async Awaitable<T> AwaitWhereStarted<T>(Awaitable<T> task)
        {
            return await task;
        }
#endif
    }
}
