using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace NOPE.Tests.DotNet
{
    /// <summary>
    /// CoreCLR replacements for the UniTask APIs that need Unity's PlayerLoop and therefore do not
    /// exist in the NuGet build of UniTask. Calls in the shared test sources are redirected here at
    /// build time (build/UnityTestSources.targets). They keep what the tests rely on: the awaited
    /// operation is truly asynchronous (not already completed) and resumes later.
    /// </summary>
    public static class UniTaskCompat
    {
        /// <summary>Unity: runs the UniTask as a coroutine. Here: an IEnumerator that blocks until it completes.</summary>
        public static IEnumerator ToCoroutine(Func<UniTask> taskFactory)
        {
            if (taskFactory == null) throw new ArgumentNullException(nameof(taskFactory));
            return new BlockingEnumerator(taskFactory().AsTask());
        }

        public static UniTask Delay(int millisecondsDelay, bool ignoreTimeScale = false, CancellationToken cancellationToken = default)
            => Task.Delay(millisecondsDelay, cancellationToken).AsUniTask(useCurrentSynchronizationContext: false);

        public static UniTask Delay(TimeSpan delayTimeSpan, bool ignoreTimeScale = false, CancellationToken cancellationToken = default)
            => Task.Delay(delayTimeSpan, cancellationToken).AsUniTask(useCurrentSynchronizationContext: false);

        public static UniTask WaitForSeconds(float duration, bool ignoreTimeScale = false, CancellationToken cancellationToken = default)
            => Task.Delay(TimeSpan.FromSeconds(duration), cancellationToken).AsUniTask(useCurrentSynchronizationContext: false);

        public static UniTask WaitForSeconds(int duration, bool ignoreTimeScale = false, CancellationToken cancellationToken = default)
            => Task.Delay(TimeSpan.FromSeconds(duration), cancellationToken).AsUniTask(useCurrentSynchronizationContext: false);

        /// <summary>Unity: waits N PlayerLoop frames. Here: N thread-pool yields.</summary>
        public static async UniTask DelayFrame(int delayFrameCount, CancellationToken cancellationToken = default)
        {
            for (var i = 0; i < delayFrameCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await UniTask.Yield();
            }
        }

        // Unity's UniTask.Run (an alias of RunOnThreadPool) accepts async delegates; the NuGet build only
        // has Run(Func<T>), which would bind `async () => ...` as Func<Task<T>>.
        public static UniTask Run(Action action) => Task.Run(action).AsUniTask(useCurrentSynchronizationContext: false);

        public static UniTask Run(Func<UniTask> asyncAction) => Task.Run(async () => await asyncAction()).AsUniTask(useCurrentSynchronizationContext: false);

        public static UniTask<T> Run<T>(Func<T> func) => Task.Run(func).AsUniTask(useCurrentSynchronizationContext: false);

        public static UniTask<T> Run<T>(Func<UniTask<T>> asyncFunc) => Task.Run(async () => await asyncFunc()).AsUniTask(useCurrentSynchronizationContext: false);

        private sealed class BlockingEnumerator : IEnumerator
        {
            private readonly Task _task;
            private bool _done;

            public BlockingEnumerator(Task task) => _task = task;

            public object Current => null;

            public bool MoveNext()
            {
                if (_done) return false;
                _done = true;
                // Rethrows the original exception (e.g. an NUnit AssertionException) unwrapped.
                _task.GetAwaiter().GetResult();
                return false;
            }

            public void Reset() => throw new NotSupportedException();
        }
    }
}
