#if NOPE_AWAITABLE
using NOPE.TestKit;
using NUnit.Framework;
using UnityEngine;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The task inputs of the Awaitable allocation cases; the same members as UniTaskAllocationInputs.
    ///
    /// An <c>Awaitable</c> is an object that may be awaited once. Unity takes it from a pool and returns it
    /// there when it was awaited, so a completion source that is reset for every input allocates nothing once
    /// the pool is warm. The Awaitable double of the .NET build has no pool: there every input, and every
    /// Awaitable an <c>async</c> method of the library returns, is a new object, and the .NET numbers of the
    /// Awaitable tables contain them.
    /// </summary>
    public static class AwaitableAllocationInputs
    {
        private static readonly AwaitableCompletionSource VoidSource = new AwaitableCompletionSource();

        /// <summary>An Awaitable that is already completed with <paramref name="value"/>.</summary>
        public static Awaitable<T> Completed<T>(T value)
        {
            var source = Source<T>.Instance;
            source.Reset();
            source.SetResult(value);
            return source.Awaitable;
        }

        /// <summary>An Awaitable without a result that is already completed.</summary>
        public static Awaitable Completed()
        {
            VoidSource.Reset();
            VoidSource.SetResult();
            return VoidSource.Awaitable;
        }

        /// <summary>Three completed Awaitables in an array that is reused by every call.</summary>
        public static Awaitable<T>[] CompletedArray<T>(T first, T second, T third)
        {
            var array = Array3<T>.Tasks;
            array[0] = Completed(first);
            array[1] = Completed(second);
            array[2] = Completed(third);
            return array;
        }

        /// <summary>The result of a call that must have completed synchronously.</summary>
        public static T Done<T>(Awaitable<T> task)
        {
            var awaiter = task.GetAwaiter();
            if (!awaiter.IsCompleted) throw new AssertionException("the call did not complete synchronously");
            return awaiter.GetResult();
        }

        /// <summary>An Awaitable that stays pending until <see cref="Complete{T}"/> is called; .NET only (the pending path).</summary>
        public static Awaitable<T> Pend<T>()
        {
            var source = new ManualAwaitable<T>();
            Pending<T>.Source = source;
            return source.Task;
        }

        /// <summary>Completes the Awaitable of the last <see cref="Pend{T}"/>.</summary>
        public static void Complete<T>(T value)
        {
            Pending<T>.Source.SetResult(value);
        }

        private static class Source<T>
        {
            public static readonly AwaitableCompletionSource<T> Instance = new AwaitableCompletionSource<T>();
        }

        private static class Array3<T>
        {
            public static readonly Awaitable<T>[] Tasks = new Awaitable<T>[3];
        }

        private static class Pending<T>
        {
            public static ManualAwaitable<T> Source;
        }
    }
}
#endif
