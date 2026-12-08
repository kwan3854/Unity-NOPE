#if NOPE_UNITASK || NOPE_AWAITABLE
using System;
#endif

#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if NOPE_AWAITABLE
using UnityEngine;
#endif

namespace NOPE.Runtime.Core
{
    /// <summary>
    /// Observes input tasks that a method takes as arguments but does not await (#60): the fallback of
    /// <c>Or(…, task)</c> when it is not needed, and the inputs of asynchronous <c>Combine</c> / <c>CombineValues</c>
    /// after the first failure, fault or cancellation.
    /// Observing reads the task's result once, when the task completes, and never delays or changes the result of
    /// the method that drops the task. A pooled source goes back to its pool, and a fault is not left for the garbage
    /// collector to report at an unrelated time.
    /// </summary>
    internal static class DroppedTask
    {
#if NOPE_UNITASK
        /// <summary>
        /// <see cref="UniTaskExtensions.Forget{T}(UniTask{T})"/>: a fault is reported through
        /// <see cref="UniTaskScheduler.UnobservedTaskException"/> when the task completes, instead of when its
        /// source is finalized.
        /// </summary>
        internal static void Observe<T>(UniTask<T> task)
        {
            try
            {
                task.Forget();
            }
#pragma warning disable CA1031 // Observing must not change the caller's result (e.g. the same pooled task passed twice, or a throwing UnobservedTaskException handler).
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }
#endif

#if NOPE_AWAITABLE
        /// <summary>
        /// Awaits the <see cref="Awaitable{T}"/> and discards its outcome (option 1 of #60 for Awaitable). Unity has
        /// no unobserved-exception channel for <see cref="Awaitable"/>, so a fault stays unreported, as it was when the
        /// task was never awaited; reading the result returns the <see cref="Awaitable"/> to its pool.
        /// </summary>
        internal static void Observe<T>(Awaitable<T> task)
        {
            if (task == null)
                return;

            try
            {
                var awaiter = task.GetAwaiter();
                if (awaiter.IsCompleted)
                    Discard(awaiter);
                else
                    awaiter.OnCompleted(() => Discard(awaiter));
            }
#pragma warning disable CA1031 // Observing must not change the caller's result.
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }

        private static void Discard<T>(Awaitable<T>.Awaiter awaiter)
        {
            try
            {
                awaiter.GetResult();
            }
#pragma warning disable CA1031 // The caller handed the task over and nobody else awaits it: its outcome is discarded on purpose.
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }
#endif
    }
}
