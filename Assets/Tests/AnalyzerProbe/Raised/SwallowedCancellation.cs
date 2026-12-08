// Analyzer probe (#146): NOPE002. The markers are explained in IgnoredResults.cs.
using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.AnalyzerProbe.Raised
{
    public sealed class SwallowedCancellation
    {
        private static UniTask<int> LoadAsync(CancellationToken token) => UniTask.FromResult(token.CanBeCanceled ? 1 : 0);

        public async UniTask<Result<int, string>> Reported(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception e) // expect NOPE002
            {
                return e.Message;
            }
        }

        public async Task ReportedWithoutAType()
        {
            try
            {
                await Task.Yield();
            }
            catch // expect NOPE002
            {
            }
        }

        public async UniTask<Result<int, string>> Filtered(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return e.Message;
            }
        }

        public async UniTask<Result<int, string>> CancellationFirst(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        public async UniTask<int> Rethrown(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async UniTask<Result<int, string>> Looked(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception e)
            {
                if (e.IsOperationCanceledException()) return "canceled";
                return e.Message;
            }
        }

        public Result<int, string> NothingAwaited(string text)
        {
            try
            {
                return int.Parse(text);
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }
    }
}
