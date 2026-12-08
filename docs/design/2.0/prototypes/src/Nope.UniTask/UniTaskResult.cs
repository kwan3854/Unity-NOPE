// NOPE 2.0 synthesis prototype (#121): the UniTask boundary of the "Guard" direction. Three members, no combinators.
#nullable enable
using System;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;

namespace NOPE
{
    public static class UniTaskResult
    {
        /// <summary>Exceptions become failures; cancellation stays cancellation (never caught).</summary>
        public static async UniTask<Result<T, Error>> Try<T>(Func<UniTask<T>> func,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            try
            {
                return await func();
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return Error.FromException(e, file, line);
            }
        }

        public static async UniTask<Result<T, E>> Try<T, E>(Func<UniTask<T>> func, Func<Exception, E> onException)
        {
            try
            {
                return await func();
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return onException(e);
            }
        }

        /// <summary>
        /// The explicit opt-in for code that cancels as part of normal play: cancellation of the awaited task becomes
        /// <see cref="Error.Canceled"/> here, once, without a throw (UniTask's SuppressCancellationThrow does the work).
        /// Nothing else in NOPE turns cancellation into a failure.
        /// </summary>
        public static async UniTask<Result<T, Error>> CancellationAsError<T>(this UniTask<Result<T, Error>> task)
        {
            var (isCanceled, result) = await task.SuppressCancellationThrow();
            return isCanceled ? Error.Canceled : result;
        }
    }
}
