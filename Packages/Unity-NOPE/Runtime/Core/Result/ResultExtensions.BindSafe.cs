#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.BindSafe.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.BindSafe.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        // The shape of MapSafe (ResultExtensions.MapSafe.cs, #99); a failure the binder returns is returned as it is.

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result,
        /// safely handling exceptions that may occur during the binding process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static Result<TNew, E> BindSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Result<TNew, E>> binder,
            Func<Exception, E> errorHandler)
        {
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return binder(result._value);
            }
            catch (Exception ex)
            {
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result, as BindSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the binder is rethrown and <paramref name="errorHandler"/>
        /// does not run; every other exception becomes Failure(errorHandler(ex)). With
        /// <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without a policy.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static Result<TNew, E> BindSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Result<TNew, E>> binder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return binder(result._value);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.BindSafe.template#BindSafe
        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result,
        /// safely handling exceptions that may occur during the binding process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.BindSafe<TOriginal, TNew, E>(new UniTask<Result<TOriginal, E>>(result), asyncBinder, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result, as BindSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the binder, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            return ResultExtensions.BindSafe<TOriginal, TNew, E>(new UniTask<Result<TOriginal, E>>(result), asyncBinder, errorHandler, policy);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result,
        /// safely handling exceptions that may occur during the binding process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.BindSafe<TOriginal, TNew, E>(asyncResult, binder, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result, as BindSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the binder, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async UniTask<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return binder(result._value);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result,
        /// safely handling exceptions that may occur during the binding process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.BindSafe<TOriginal, TNew, E>(asyncResult, asyncBinder, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result, as BindSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the binder, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
#if ENABLE_MONO || ENABLE_IL2CPP || NOPE_SYNC_FAST_PATH
        public static UniTask<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            // #82: as MapSafe(UniTask<Result>, async selector, errorHandler, policy) in ResultExtensions.MapSafe.cs.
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
                        UniTask<Result<TNew, E>> task = default;
                        var pending = false;
                        try
                        {
                            task = asyncBinder(result._value);
                            var awaiter = task.GetAwaiter();
                            pending = !awaiter.IsCompleted;
                            if (!pending) outcome = awaiter.GetResult();
                        }
                        catch (Exception ex)
                        {
                            if (policy.Propagates(ex)) throw;
                            outcome = FailedBeforeSuspension<TNew, E>(ex, errorHandler);
                        }

                        if (pending) return AwaitBound(task, errorHandler, policy);
                    }

                    completed = true;
                }
            }
            catch (Exception ex)
            {
                return UniTask.FromException<Result<TNew, E>>(ex);
            }

            if (!completed) return BindSafeCore<TOriginal, TNew, E>(asyncResult, asyncBinder, errorHandler, policy);
            return new UniTask<Result<TNew, E>>(outcome);
        }

        private static async UniTask<Result<TNew, E>> BindSafeCore<TOriginal, TNew, E>(
            UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
#else
        public static async UniTask<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this UniTask<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, UniTask<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
#endif
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            UniTask<Result<TNew, E>> task;
            try
            {
                task = asyncBinder(result._value);
                var awaiter = task.GetAwaiter();
                if (awaiter.IsCompleted) return awaiter.GetResult();
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return FailedBeforeSuspension<TNew, E>(ex, errorHandler);
            }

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

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.BindSafe.template#BindSafe
        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result,
        /// safely handling exceptions that may occur during the binding process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.BindSafe<TOriginal, TNew, E>(result, asyncBinder, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result, as BindSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the binder, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Result<TOriginal, E> result,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return await AwaitWhereStarted(asyncBinder(result._value));
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result,
        /// safely handling exceptions that may occur during the binding process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.BindSafe<TOriginal, TNew, E>(asyncResult, binder, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result, as BindSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the binder, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Result<TNew, E>> binder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return binder(result._value);
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result,
        /// safely handling exceptions that may occur during the binding process.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.BindSafe<TOriginal, TNew, E>(asyncResult, asyncBinder, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Flat-maps (binds) the value of a successful Result into another Result, as BindSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the binder, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        /// <returns>A new Result containing the bound value or an error if an exception occurred.</returns>
        public static async Awaitable<Result<TNew, E>> BindSafe<TOriginal, TNew, E>(
            this Awaitable<Result<TOriginal, E>> asyncResult,
            Func<TOriginal, Awaitable<Result<TNew, E>>> asyncBinder,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            if (!result.IsSuccess) return new Result<TNew, E>(default, false, result._error);

            try
            {
                return await AwaitWhereStarted(asyncBinder(result._value));
            }
            catch (Exception ex)
            {
                if (policy.Propagates(ex)) throw;
                return new Result<TNew, E>(default, false, errorHandler(ex));
            }
        }
#endif
    }
}
