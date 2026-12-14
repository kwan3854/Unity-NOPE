// Analyzer probe (#146): a .globalconfig next to the asmdef names the rules. It lowers NOPE001 to Info
// ("suggestion"), so the compiler prints nothing for the ignored result, and it turns NOPE002 on as a
// warning, so the compiler prints the catch. It turns NOPE006 and NOPE007 on as warnings and NOPE008 on
// at Info (#306), the way the CHANGELOG tells a project to. A line that ends in "silent NOPE00x" is reported at a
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

        public void AsyncCallback()
        {
            _ = Save().Tap(new Action<int>(async x => await LoadAsync())); // expect NOPE006
        }

        public Result<int, string> DefaultResult() => default(Result<int, string>); // expect NOPE007

        public Result<int, string> NullArgument() => Result<int, string>.Failure(null); // silent NOPE008
    }
}
