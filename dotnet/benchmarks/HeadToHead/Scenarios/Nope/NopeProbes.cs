// NOPE's thread-affinity probes (Common/Affinity.cs): its operators await their source and add nothing, so the step
// runs where the source completes.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.HeadToHead
{
    public static class Probes
    {
        /// <summary>The probes, in order: the hand-written twins, then NOPE's.</summary>
        public static List<ProbeSpec> Specs()
        {
            const string Code = "NOPE on UniTask";
            var probes = Affinity.HandSpecs();
            probes.Add(new ProbeSpec("nope.task.run", Affinity.TaskRunAsUniTask, Code, r => OverTaskRun(r).AsTask()));
            probes.Add(new ProbeSpec("nope.unitask.source", Affinity.UniTaskSource, Code, r => OverUniTaskSource(r).AsTask()));
            probes.Add(new ProbeSpec("nope.unitask.pool", Affinity.SwitchToThreadPool, Code, r => OverThreadPool(r).AsTask()));
            return probes;
        }

        /// <summary>The probes on a simulated main thread (the CoreCLR host's `probe`).</summary>
        public static string[] Run()
        {
            return Specs().ConvertAll(Affinity.Probe).ToArray();
        }

        private static UniTask<Result<int, GameError>> OverTaskRun(Action<int> record)
        {
            return Task.Run(static () => Result<int, GameError>.Success(Affinity.Work()))
                .AsUniTask()
                .Map(static v => v + 1)
                .Tap(v => record(Environment.CurrentManagedThreadId));
        }

        private static UniTask<Result<int, GameError>> OverUniTaskSource(Action<int> record)
        {
            var source = new UniTaskCompletionSource<Result<int, GameError>>();
            Affinity.OnPoolThread(v => source.TrySetResult(Result<int, GameError>.Success(v)));
            return source.Task
                .Map(static v => v + 1)
                .Tap(v => record(Environment.CurrentManagedThreadId));
        }

        private static UniTask<Result<int, GameError>> OverThreadPool(Action<int> record)
        {
            return ParseOnThreadPool()
                .Map(static v => v + 1)
                .Tap(v => record(Environment.CurrentManagedThreadId));
        }

        private static async UniTask<Result<int, GameError>> ParseOnThreadPool()
        {
            await UniTask.SwitchToThreadPool();
            return Result<int, GameError>.Success(Affinity.Work());
        }
    }
}
