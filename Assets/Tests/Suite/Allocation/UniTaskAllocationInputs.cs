#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Allocation
{
    /// <summary>
    /// The task inputs of the UniTask allocation cases. A completed <c>UniTask&lt;T&gt;</c> is a struct around
    /// its value, so a completed input costs nothing. AwaitableAllocationInputs has the same members for the
    /// Awaitable flavor.
    /// </summary>
    public static class UniTaskAllocationInputs
    {
        /// <summary>A task that is already completed with <paramref name="value"/>.</summary>
        public static UniTask<T> Completed<T>(T value)
        {
            return UniTask.FromResult(value);
        }

        /// <summary>A task without a result that is already completed.</summary>
        public static UniTask Completed()
        {
            return UniTask.CompletedTask;
        }

        /// <summary>Three completed tasks in an array that is reused by every call.</summary>
        public static UniTask<T>[] CompletedArray<T>(T first, T second, T third)
        {
            var array = Array3<T>.Tasks;
            array[0] = Completed(first);
            array[1] = Completed(second);
            array[2] = Completed(third);
            return array;
        }

        /// <summary>The result of a call that must have completed synchronously.</summary>
        public static T Done<T>(UniTask<T> task)
        {
            if (task.Status != UniTaskStatus.Succeeded) throw new AssertionException("the call did not complete successfully and synchronously: " + task.Status);
            return task.GetAwaiter().GetResult();
        }

        /// <summary>A task that stays pending until <see cref="Complete{T}"/> is called; .NET only (the pending path).</summary>
        public static UniTask<T> Pend<T>()
        {
            var source = new ManualUniTask<T>();
            Pending<T>.Source = source;
            return source.Task;
        }

        /// <summary>Completes the task of the last <see cref="Pend{T}"/>.</summary>
        public static void Complete<T>(T value)
        {
            Pending<T>.Source.SetResult(value);
        }

        private static class Array3<T>
        {
            public static readonly UniTask<T>[] Tasks = new UniTask<T>[3];
        }

        private static class Pending<T>
        {
            public static ManualUniTask<T> Source;
        }
    }
}
#endif
