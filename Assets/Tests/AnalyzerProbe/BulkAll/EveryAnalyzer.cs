// Analyzer probe (#146): the .globalconfig next to the asmdef turns every analyzer diagnostic into an
// error. A line for many rules at once does not turn on a rule that is off, so NOPE002 to NOPE008 stay
// off: if the catch, the read of Value, the lambda, the Maybe of a Texture2D or the last three methods below
// were reported, it would be an error, this assembly would not compile and the Unity job would fail. NOPE001 is on, so here an ignored result is an error (the .NET tests show that with these
// sources, ProbeSourceTests); the one below is silenced in place, which works for an error too.
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.BulkAll
{
    public sealed class EveryAnalyzer
    {
        private static Result<int, string> Save() => Result<int, string>.Success(1);

        private static UniTask<int> LoadAsync() => UniTask.FromResult(1);

        public void Ignored()
        {
#pragma warning disable NOPE001
            Save();
#pragma warning restore NOPE001
        }

        public int Unchecked() => Save().Value;

        public Result<int, string> Captured(int bonus) => Save().Map(x => x + bonus);

        public NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D> Wrapped(UnityEngine.Texture2D icon) => NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D>.From(icon);

        public async UniTask<Result<int, string>> Swallowed()
        {
            try
            {
                return await LoadAsync();
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        public void AsyncCallback()
        {
            _ = Save().Tap(new Action<int>(async x => await LoadAsync()));
        }

        public Result<int, string> DefaultResult() => default(Result<int, string>);

        public Result<int, string> NullArgument() => Result<int, string>.Failure(null);
    }
}
