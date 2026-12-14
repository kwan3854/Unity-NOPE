// The UniTask half of the asynchronous callbacks and task receivers (AwaitableHelpers.cs is the other). An async method
// without an await completes its task before it returns.
#pragma warning disable CS1998
namespace Game
{
    using System;
    using Cysharp.Threading.Tasks;
    using NOPE.Runtime.Core.Result;

    public static partial class UniTaskSites
    {
        private static async UniTask<T> Done<T>(T value) => value;

        private static async UniTask Done() { }

        private static UniTask<Result<int, string>> TR() => Done(P.R);

        private static UniTask<Result<int, string>> TRF() => Done(P.RF);

        private static UniTask<int> OneTask() { P.Hit("OneTask"); return Done(1); }

        private static UniTask<int> IncTask(int x) { P.Hit("IncTask"); return Done(x + 1); }

        private static UniTask<Result<int, string>> HalfTask(int x) { P.Hit("HalfTask"); return Done(Result<int, string>.Success(x * 10)); }

        private static UniTask LogTask(int x) { P.Hit("LogTask"); return Done(); }

        private static UniTask LogTask0() { P.Hit("LogTask0"); return Done(); }

        // A task that is canceled when it is returned: an async method that ends with an OperationCanceledException.
        private static async UniTask<int> CancelTask0() { P.Hit("CancelTask0"); throw new OperationCanceledException(); }

        private static async UniTask<int> CancelTask(int x) { P.Hit("CancelTask"); throw new OperationCanceledException(); }

        private static async UniTask<Result<int, string>> HalfCancelTask(int x) { P.Hit("HalfCancelTask"); throw new OperationCanceledException(); }

        private static async UniTask LogCancelTask(int x) { P.Hit("LogCancelTask"); throw new OperationCanceledException(); }

        private static async UniTask LogCancelTask0() { P.Hit("LogCancelTask0"); throw new OperationCanceledException(); }

        // A callback that throws before it returns its task.
        private static UniTask<int> ThrowCancelTask0() { P.Hit("ThrowCancelTask0"); throw new OperationCanceledException(); }

        private static UniTask<int> ThrowCancelTask(int x) { P.Hit("ThrowCancelTask"); throw new OperationCanceledException(); }

        // A task that has failed when it is returned.
        private static async UniTask<int> FaultTask(int x) { P.Hit("FaultTask"); throw new InvalidOperationException("boom"); }
    }
}

namespace UserLibrary
{
    using System;
    using System.Threading;
    using Cysharp.Threading.Tasks;
    using NOPE.Runtime.Core.Result;

    /// <summary>
    /// Additional same-level user extensions (UniTask shapes) that show the three same-level silent-rebind shapes
    /// (a supertype of CatchPolicy, a trailing optional parameter, a `this in` receiver) plus CancellationToken.
    /// </summary>
    public static class SameLevelUniTaskUserExtensions
    {
        public static UniTask<Result<TNew, E>> MapSafe<T, TNew, E>(this UniTask<Result<T, E>> asyncResult, Func<T, TNew> selector, Func<Exception, E> errorHandler, object context)
        {
            P.Hit("the user's MapSafe(context " + (context ?? "null") + ")");
            return asyncResult.MapSafe(selector, errorHandler);
        }

        public static UniTask<Result<TNew, E>> BindSafe<T, TNew, E>(this UniTask<Result<T, E>> asyncResult, Func<T, Result<TNew, E>> binder, Func<Exception, E> errorHandler, float delaySeconds, string tag = null)
        {
            P.Hit("the user's BindSafe(delaySeconds " + delaySeconds + ")");
            return asyncResult.BindSafe(binder, errorHandler);
        }

        public static UniTask<Result<T, E>> TapSafe<T, E>(this in Result<T, E> result, Func<T, UniTask> asyncAction, Func<Exception, E> errorHandler, CancellationToken ct)
        {
            P.Hit("the user's in TapSafe(ct)");
            return result.TapSafe(asyncAction, errorHandler);
        }

        public static UniTask<Result<T, E>> TapSafe<T, E>(this Result<T, E> result, Func<UniTask> asyncAction, Func<Exception, E> errorHandler, CancellationToken ct)
        {
            P.Hit("the user's TapSafe(ct)");
            return result.TapSafe(asyncAction, errorHandler);
        }
    }
}
