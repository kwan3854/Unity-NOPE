#if NOPE_SEEDED_LEAK
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NUnit.Framework;
#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
using System.Threading;
using Cysharp.Threading.Tasks;
#endif
#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace NOPE.Tests.Suite
{
    /// <summary>
    /// Evidence for gate 9 (#63, #54), not an active test: compiled only with the define
    /// NOPE_SEEDED_LEAK. It leaves a faulted task and a canceled task unobserved, and the run must then
    /// FAIL in <see cref="UnobservedExceptionFixture"/>. docs/testing/README.md has the commands for
    /// every runtime.
    ///
    ///   faulted Task      dropped; reported by TaskScheduler when it is finalized
    ///   faulted UniTask   an async UniTask method that faults after a suspension, dropped (the #54
    ///                     mechanism: a legacy test called an async overload and never awaited it)
    ///   canceled UniTask  an async UniTask method that is canceled after a suspension, forgotten
    ///                     (Forget, as a callback task that a library defect does not await)
    ///   faulted Awaitable an async Awaitable method that faults after a suspension, dropped. Only in the
    ///                     .NET Awaitable build: the double reports it; Unity's Awaitable reports nothing
    ///                     (docs/testing/README.md, gate 9).
    /// </summary>
    public sealed class SeededLeakTests
    {
        [Test]
        public void SeededLeak_LeavesAFaultedAndACanceledTaskUnobserved()
        {
            LeakFaultedTask();
#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
            LeakFaultedUniTask();
            LeakCanceledUniTask();
#endif
#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
            LeakFaultedAwaitable();
#endif
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LeakFaultedTask()
        {
            Task.FromException(new InvalidOperationException("seeded leak: faulted Task"));
        }

#if NOPE_UNITASK || UNITY_5_3_OR_NEWER
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LeakFaultedUniTask()
        {
            var gate = new UniTaskCompletionSource();
            FaultsAfterASuspension(gate.Task);
            gate.TrySetResult();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LeakCanceledUniTask()
        {
            var gate = new UniTaskCompletionSource();
            var token = new CancellationTokenSource();
            token.Cancel();
            CanceledAfterASuspension(gate.Task, token.Token).Forget();
            gate.TrySetResult();
        }

        private static async UniTask FaultsAfterASuspension(UniTask gate)
        {
            await gate;
            throw new InvalidOperationException("seeded leak: faulted UniTask");
        }

        private static async UniTask CanceledAfterASuspension(UniTask gate, CancellationToken token)
        {
            await gate;
            throw new OperationCanceledException("seeded leak: canceled UniTask", token);
        }
#endif

#if NOPE_AWAITABLE && !UNITY_5_3_OR_NEWER
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LeakFaultedAwaitable()
        {
            var gate = new AwaitableCompletionSource();
            _ = FaultsAfterASuspension(gate.Awaitable);
            gate.SetResult();
        }

        private static async Awaitable FaultsAfterASuspension(Awaitable gate)
        {
            await gate;
            throw new InvalidOperationException("seeded leak: faulted Awaitable");
        }
#endif
    }
}
#endif
