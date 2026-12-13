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

#if NOPE_UNITASK // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapSafe.template#TapSafe
        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<T, UniTask> asyncAction,
            Func<Exception, E> errorHandler)
        {
            try
            {
                if (result.IsSuccess)
                    await asyncAction(result._value);
                return result;
            }
            catch (Exception e)
            {
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action<T> action,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<T, UniTask> asyncAction,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<UniTask> asyncAction,
            Func<Exception, E> errorHandler)
        {
            try
            {
                if (result.IsSuccess)
                    await asyncAction();
                return result;
            }
            catch (Exception e)
            {
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Action action,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async UniTask<Result<T, E>> TapSafe<T, E>(
            this UniTask<Result<T, E>> asyncResult,
            Func<UniTask> asyncAction,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }
#endif

#if NOPE_AWAITABLE // generated from dotnet/tools/AsyncOverloads/Templates/Result/ResultExtensions.TapSafe.template#TapSafe
        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<T, Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
        {
            try
            {
                if (result.IsSuccess)
                    await asyncAction(result._value);
                return result;
            }
            catch (Exception e)
            {
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action<T> action,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<T, Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Result<T, E> result,
            Func<Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
        {
            try
            {
                if (result.IsSuccess)
                    await asyncAction();
                return result;
            }
            catch (Exception e)
            {
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Action action,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }

        public static async Awaitable<Result<T, E>> TapSafe<T, E>(
            this Awaitable<Result<T, E>> asyncResult,
            Func<Awaitable> asyncAction,
            Func<Exception, E> errorHandler)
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
                return new Result<T, E>(default, false, errorHandler(e));
            }
        }
#endif
    }
}
