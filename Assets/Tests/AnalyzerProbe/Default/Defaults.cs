// Analyzer probe (#146): what a project gets without asking. This assembly has no ruleset, no
// .globalconfig and no csc.rsp. NOPE001 is a warning, so the compiler prints the marked line on every
// Unity version. NOPE002, NOPE003 and NOPE004 are off until a project names them, so the catch, the
// read of Value and the lambda below must not appear in the log.
// The last two methods silence one place each: the compiler must print nothing for them.
using System;
using System.Diagnostics.CodeAnalysis;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.Default
{
    public sealed class Defaults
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

        public int Unchecked() => Save().Value;

        public Result<int, string> Captured(int bonus) => Save().Map(x => x + bonus);

        public void SilencedByPragma()
        {
#pragma warning disable NOPE001
            Save();
#pragma warning restore NOPE001
        }

        [SuppressMessage("NOPE", "NOPE001", Justification = "The probe shows that the attribute silences the rule.")]
        public void SilencedByAttribute()
        {
            Save();
        }
    }
}
