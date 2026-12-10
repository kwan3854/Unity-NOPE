// NOPE's thread-affinity probes (Common/Affinity.cs): its operators await their source and add nothing, so the step
// runs where the source completes.
using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.HeadToHead
{
    public static class Probes
    {
        public static string[] Run()
        {
            const string Code = "NOPE on UniTask";
            var lines = Affinity.HandProbes();
            lines.Add(Affinity.Probe("nope.task.run", Affinity.TaskRunAsUniTask, Code, r => OverTaskRun(r).AsTask()));
            lines.Add(Affinity.Probe("nope.unitask.source", Affinity.UniTaskSource, Code, r => OverUniTaskSource(r).AsTask()));
            lines.Add(Affinity.Probe("nope.unitask.pool", Affinity.SwitchToThreadPool, Code, r => OverThreadPool(r).AsTask()));
            return lines.ToArray();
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
