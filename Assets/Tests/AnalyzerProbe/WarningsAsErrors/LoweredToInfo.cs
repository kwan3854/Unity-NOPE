// Analyzer probe (#146): an assembly that treats warnings as errors (csc.rsp next to the asmdef holds
// -warnaserror+) and ignores a result. NOPE001 is a warning, so without more this assembly does not
// compile: the .NET tests show that with these sources (ProbeSourceTests), because a compile error here
// would stop the whole Unity job. WarningsAsErrors.ruleset holds the one line that lowers NOPE001 to
// Info, and with it the assembly compiles on every Unity version. NOPE002 to NOPE008 are off until a
// project names them, so the catch, the read of Value, the lambda, the Maybe of a Texture2D and the last
// three methods below neither fail this build nor appear in the log.
// A line that ends in "silent NOPE00x" is one the analyzer reports at a severity that the compiler does
// not print (the .NET tests check that it is reported); in a Unity log it must not appear.
// Keep this file free of compiler warnings: here every warning is an error.
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.WarningsAsErrors
{
    public sealed class LoweredToInfo
    {
        private static Result<int, string> Save() => Result<int, string>.Success(1);

        private static UniTask<int> LoadAsync() => UniTask.FromResult(1);

        public void Ignored()
        {
            Save(); // silent NOPE001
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
