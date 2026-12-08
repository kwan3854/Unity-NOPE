// Analyzer probe (#146): the default severity in an assembly that treats warnings as errors (csc.rsp next
// to the asmdef holds -warnaserror+; no ruleset). This is a project that compiled with NOPE 1.5.0 and
// has findings of both rules. It must still compile on every Unity version, and the compiler must print
// nothing for it. A line that ends in "silent NOPE00x" is one the analyzer reports at its default
// severity (the .NET tests check that); in a Unity log it must not appear as a warning or an error.
// Keep this file free of compiler warnings: here every warning is an error.
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.WarningsAsErrors
{
    public sealed class DefaultSeverity
    {
        private static Result<int, string> Save() => Result<int, string>.Success(1);

        private static UniTask<int> LoadAsync() => UniTask.FromResult(1);

        public void Ignored()
        {
            Save(); // silent NOPE001
        }

        public async UniTask<Result<int, string>> Swallowed()
        {
            try
            {
                return await LoadAsync();
            }
            catch (Exception e) // silent NOPE002
            {
                return e.Message;
            }
        }
    }
}
