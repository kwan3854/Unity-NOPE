#nullable enable

using System;

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapSafe.template
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapSafe.template
using UnityEngine;
#endif

namespace NOPE.Runtime.Core.Result
{
    public static partial class ResultExtensions
    {
        public static Result<T, E> TapSafe<T, E>(
            this Result<T, E> result,
            Action<T> action,
            Func<Exception, E> errorHandler)

        {
            try
            {
                if (result.IsSuccess)
                    action(result._value);
                return result;
            }
            catch (Exception e)
            {
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static Result<T, E> TapSafe<T, E>(
            this Result<T, E> result,
            Action action,
            Func<Exception, E> errorHandler)

        {
            try
            {
                if (result.IsSuccess)
                    action();
                return result;
            }
            catch (Exception e)
            {
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        /// <summary>
        /// Runs the action on the value of a successful Result and returns the Result, as TapSafe without a policy
        /// does, with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action is rethrown and <paramref name="errorHandler"/>
        /// does not run; every other exception becomes Failure(errorHandler(ex)). With
        /// <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without a policy.
        /// </summary>
        public static Result<T, E> TapSafe<T, E>(
            this Result<T, E> result,
            Action<T> action,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            try
            {
                if (result.IsSuccess)
                    action(result._value);
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        /// <summary>
        /// Runs the action when the Result is a success and returns the Result, as TapSafe without a policy does,
        /// with a <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action is rethrown and <paramref name="errorHandler"/>
        /// does not run; every other exception becomes Failure(errorHandler(ex)). With
        /// <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without a policy.
        /// </summary>
        public static Result<T, E> TapSafe<T, E>(
            this Result<T, E> result,
            Action action,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            try
            {
                if (result.IsSuccess)
                    action();
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapSafe.template#TapSafe
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<T, UniTask> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(new UniTask<Result<T, E>>(result), asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action on the value of a successful Result and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<T, UniTask> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            return ResultExtensions.TapSafe<T, E>(new UniTask<Result<T, E>>(result), asyncAction, errorHandler, policy);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<T> action,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, action, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action on the value of a successful Result and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<T> action,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    action(result._value);
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action on the value of a successful Result and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    await asyncAction(result._value);
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<UniTask> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(new UniTask<Result<T, E>>(result), asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action when the Result is a success and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<UniTask> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            return ResultExtensions.TapSafe<T, E>(new UniTask<Result<T, E>>(result), asyncAction, errorHandler, policy);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action action,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, action, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action when the Result is a success and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action action,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    action();
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<UniTask> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action when the Result is a success and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<UniTask> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    await asyncAction();
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapSafe.template#TapSafe
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<T, Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(result, asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action on the value of a successful Result and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<T, Awaitable> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            try
            {
                if (result.IsSuccess)
                    await asyncAction(result._value);
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action<T> action,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, action, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action on the value of a successful Result and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action<T> action,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    action(result._value);
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action on the value of a successful Result and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    await asyncAction(result._value);
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(result, asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action when the Result is a success and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<Awaitable> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            try
            {
                if (result.IsSuccess)
                    await asyncAction();
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action action,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, action, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action when the Result is a success and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action action,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    action();
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public static Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
        {
            return ResultExtensions.TapSafe<T, E>(asyncResult, asyncAction, errorHandler, CatchPolicy.IncludeCancellation);
        }

        /// <summary>
        /// Runs the action when the Result is a success and returns the Result, as TapSafe without a policy does, with a
        /// <see cref="CatchPolicy"/> (#106). With <see cref="CatchPolicy.PropagateCancellation"/> an
        /// <see cref="OperationCanceledException"/> of the action, thrown or as the end of its task, is not handed to
        /// <paramref name="errorHandler"/>: the returned task is canceled. Every other exception becomes
        /// Failure(errorHandler(ex)). With <see cref="CatchPolicy.IncludeCancellation"/> this is the overload without
        /// a policy.
        /// </summary>
        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Awaitable> asyncAction,
            Func<Exception, E> errorHandler,
            CatchPolicy policy)
        {
            var result = await asyncResult;
            try
            {
                if (result.IsSuccess)
                    await asyncAction();
                return result;
            }
            catch (Exception e)
            {
                if (policy.Propagates(e)) throw;
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }
#endif
    }
}
