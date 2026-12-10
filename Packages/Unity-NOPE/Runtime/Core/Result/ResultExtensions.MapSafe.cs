using System;

#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        // MapSafe and BindSafe call the callback inside a try of their own (#99): no closure, no delegate, and one
        // nested async method only, AwaitWhereStarted below, which an async callback of the Awaitable flavor goes
        // through to keep 1.6.0's thread rule for the handler. Before #99 they passed a lambda to Result.Of, and the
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

#if NOPE_UNITASK
        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
        {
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
                return FailedBeforeSuspension<TNew, E>(ex, errorHandler);
            }

            try
            {
                return new Result<TNew, E>(await task, true, default);
            }
            catch (Exception ex)
            {
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler)
        {
            var result = await asyncResult;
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
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async UniTask<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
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
                return FailedBeforeSuspension<TNew, E>(ex, errorHandler);
            }

            try
            {
                return new Result<TNew, E>(await task, true, default);
            }
            catch (Exception ex)
            {
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// The failure of an async callback of MapSafe or BindSafe that ended before anything was pending: it threw before
        /// it returned its task, or its task had already failed. Before #99 the callback ran in an async lambda that
        /// Result.Of awaited, and UniTask returns <c>UniTask.FromException(ex)</c> for an async method that ends with an
        /// exception before it suspends. So the handler receives what awaiting that task throws, and an exception of the
        /// handler leaves as awaiting <c>UniTask.FromException</c> throws it, as it left Result.Of. FromException keeps every
        /// exception except an OperationCanceledException, which comes out as a new instance with the same token
        /// (X7 of docs/testing/behavior-contract.md, #78). Only failures take this path. GetResult on such a task always
        /// throws: the two <c>return</c> statements that call it never return.
        /// </summary>
        private static Result<TNew, E> FailedBeforeSuspension<TNew, E>(Exception exception, Func<Exception, E> errorHandler)
        {
            try
            {
                return UniTask.FromException<Result<TNew, E>>(exception).GetAwaiter().GetResult();
            }
            catch (Exception rethrown)
            {
                exception = rethrown;
            }

            try
            {
                return new Result<TNew, E>(default, false, errorHandler(exception));
            }
            catch (Exception handlerException)
            {
                return UniTask.FromException<Result<TNew, E>>(handlerException).GetAwaiter().GetResult();
            }
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
        {
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(await AwaitWhereStarted(asyncSelector, result._value), true, default);
            }
            catch (Exception ex)
            {
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, TNew> selector,
            Func<Exception, E> errorHandler)
        {
            var result = await asyncResult;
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
        /// Maps the value of a successful Result into a new form.
        /// safely handling exceptions that may occur during the mapping process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> MapSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<TNew>> asyncSelector,
            Func<Exception, E> errorHandler)
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return new Result<TNew, E>(await AwaitWhereStarted(asyncSelector, result._value), true, default);
            }
            catch (Exception ex)
            {
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Calls the async callback of MapSafe or BindSafe and awaits it in an async method of its own, so that the
        /// error handler runs on the kind of thread that called the callback, as in 1.6.0, whichever thread completes
        /// the callback's Awaitable. With a Result receiver, or an Awaitable&lt;Result&gt; receiver that has already
        /// completed, that is the kind of thread that started the call; with a pending Awaitable&lt;Result&gt; receiver
        /// it is the kind of thread on which the receiver resumed the call. Unity posts the continuation of an async
        /// Awaitable method back to the kind of thread (main or background) that started it, and an Awaitable of an
        /// AwaitableCompletionSource has no such rule: its continuation runs on the thread that completes it. Until
        /// 1.6.0 the callback ran in an async lambda that Result.Of awaited; this method keeps that boundary without
        /// the closure, the delegate and Result.Of (#99, review of #194). An async Awaitable method keeps the exception
        /// it ends with, so the handler receives the instance the callback threw, as before (X7 does not apply to
        /// Awaitable, #78).
        /// </summary>
        private static async Awaitable<T> AwaitWhereStarted<TArg, T>(Func<TArg, Awaitable<T>> callback, TArg value)
        {
            return await callback(value);
        }
#endif
    }
}
