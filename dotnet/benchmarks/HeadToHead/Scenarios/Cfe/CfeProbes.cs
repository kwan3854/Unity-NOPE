// CFE's thread-affinity probes (Common/Affinity.cs): CFE's Task extensions await with
// ConfigureAwait(Result.Configuration.DefaultConfigureAwait), false by default; each Task probe runs with both settings.
// Its ValueTask extensions (the net8.0 asset only, H2H_CFE_VALUETASK) are probed once, with the default setting.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
#if H2H_CFE_VALUETASK
using CSharpFunctionalExtensions.ValueTasks;
#endif

namespace NOPE.HeadToHead
{
    public static class Probes
    {
        /// <summary>
        /// The probes, in order: the hand-written twins, then CFE's, each CFE probe with the DefaultConfigureAwait it
        /// runs with (its <see cref="ProbeSpec.Before"/>). Running them changes that setting: <see cref="Run"/> puts it
        /// back, and a player quits after its probes.
        /// </summary>
        public static List<ProbeSpec> Specs()
        {
            const string Default = "CFE on Task, DefaultConfigureAwait = false (the default)";
            const string Context = "CFE on Task, DefaultConfigureAwait = true";
            Action byDefault = () => Result.Configuration.DefaultConfigureAwait = false;
            Action onContext = () => Result.Configuration.DefaultConfigureAwait = true;
            var probes = Affinity.HandSpecs();
            probes.Add(new ProbeSpec("cfe.task.run", Affinity.TaskRun, Default, OverTaskRun, byDefault));
            probes.Add(new ProbeSpec("cfe.task.source", Affinity.TaskSource, Default, OverTaskSource, byDefault));
            probes.Add(new ProbeSpec("cfe.task.run.context", Affinity.TaskRun, Context, OverTaskRun, onContext));
            probes.Add(new ProbeSpec("cfe.task.source.context", Affinity.TaskSource, Context, OverTaskSource, onContext));
#if H2H_CFE_VALUETASK
            probes.Add(new ProbeSpec("cfe.valuetask.source", Affinity.TaskSourceAsValueTask,
                "CFE on ValueTask, DefaultConfigureAwait = false (the default)", OverValueTaskSource, byDefault));
#endif
            return probes;
        }

        /// <summary>The probes on a simulated main thread (the CoreCLR host's `probe`); restores DefaultConfigureAwait.</summary>
        public static string[] Run()
        {
            var saved = Result.Configuration.DefaultConfigureAwait;
            try
            {
                return Specs().ConvertAll(Affinity.Probe).ToArray();
            }
            finally
            {
                Result.Configuration.DefaultConfigureAwait = saved;
            }
        }

        private static Task OverTaskRun(Action<int> record)
        {
            return Task.Run(static () => Result.Success<int, GameError>(Affinity.Work()))
                .Map(static v => v + 1)
                .Tap(v => record(Environment.CurrentManagedThreadId));
        }

        private static Task OverTaskSource(Action<int> record)
        {
            var source = new TaskCompletionSource<Result<int, GameError>>();
            Affinity.OnPoolThread(v => source.TrySetResult(Result.Success<int, GameError>(v)));
            return source.Task
                .Map(static v => v + 1)
                .Tap(v => record(Environment.CurrentManagedThreadId));
        }
#if H2H_CFE_VALUETASK

        private static Task OverValueTaskSource(Action<int> record)
        {
            var source = new TaskCompletionSource<Result<int, GameError>>();
            Affinity.OnPoolThread(v => source.TrySetResult(Result.Success<int, GameError>(v)));
            return new ValueTask<Result<int, GameError>>(source.Task)
                .Map(static v => v + 1)
                .Tap(v => record(Environment.CurrentManagedThreadId))
                .AsTask();
        }
#endif
    }
}
