// CFE's thread-affinity probes (Common/Affinity.cs): CFE awaits with
// ConfigureAwait(Result.Configuration.DefaultConfigureAwait), false by default; each probe runs with both settings.
using System;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;

namespace NOPE.HeadToHead
{
    public static class Probes
    {
        public static string[] Run()
        {
            const string Default = "CFE on Task, DefaultConfigureAwait = false (the default)";
            const string Context = "CFE on Task, DefaultConfigureAwait = true";
            var lines = Affinity.HandProbes();
            var saved = Result.Configuration.DefaultConfigureAwait;
            try
            {
                Result.Configuration.DefaultConfigureAwait = false;
                lines.Add(Affinity.Probe("cfe.task.run", Affinity.TaskRun, Default, OverTaskRun));
                lines.Add(Affinity.Probe("cfe.task.source", Affinity.TaskSource, Default, OverTaskSource));
                Result.Configuration.DefaultConfigureAwait = true;
                lines.Add(Affinity.Probe("cfe.task.run.context", Affinity.TaskRun, Context, OverTaskRun));
                lines.Add(Affinity.Probe("cfe.task.source.context", Affinity.TaskSource, Context, OverTaskSource));
            }
            finally
            {
                Result.Configuration.DefaultConfigureAwait = saved;
            }

            return lines.ToArray();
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
    }
}
