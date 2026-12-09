// Analyzer probe (#146): a .globalconfig next to the asmdef names both rules. It lowers NOPE001 to Info
// ("suggestion"), so the compiler prints nothing for the ignored result, and it turns NOPE002 on as a
// warning, so the compiler prints the catch. A line that ends in "silent NOPE00x" is reported at a
// severity that the compiler does not print; in a Unity log it must not appear.
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.GlobalConfig
{
    public sealed class PerRule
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
            catch (Exception e) // expect NOPE002
            {
                return e.Message;
            }
        }
    }
}
