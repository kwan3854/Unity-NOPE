// Analyzer probe (#146): the .globalconfig next to the asmdef turns every analyzer diagnostic of the
// category "Reliability" into an error. The NOPE rules have a category of their own ("NOPE"), so the
// line does not reach them: NOPE001 stays the warning it is, and NOPE002 stays off. If either became an
// error, this assembly would not compile and the Unity job would fail.
using System;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.BulkCategory
{
    public sealed class CategoryReliability
    {
        private static Result<int, string> Save() => Result<int, string>.Success(1);

        private static UniTask<int> LoadAsync() => UniTask.FromResult(1);

        public void Ignored()
        {
            Save(); // expect NOPE001
        }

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
    }
}
