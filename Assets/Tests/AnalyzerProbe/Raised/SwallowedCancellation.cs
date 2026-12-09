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

        public int Cleanups { get; private set; }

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

        /// <summary>The earlier clause takes one kind of cancellation: the others reach the catch of everything.</summary>
        public async UniTask<Result<int, string>> ReportedAfterAClauseForSomeCancellations(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (TaskCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e) // expect NOPE002
            {
                return e.Message;
            }
        }

        /// <summary>The usual way to tell the caller's own cancellation from a timeout: the author decided what the second clause gets.</summary>
        public async UniTask<Result<int, string>> OwnCancellationFirst(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        /// <summary>UniTask's own test of the caught exception takes every cancellation.</summary>
        public async UniTask<Result<int, string>> UniTaskTestFirst(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception e) when (e.IsOperationCanceledException())
            {
                throw;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        /// <summary>A try without a catch clause catches nothing: the rethrow leaves the catch block.</summary>
        public async UniTask<int> RethrownInsideATryFinally(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception)
            {
                try
                {
                    throw;
                }
                finally
                {
                    Cleanups++;
                }
            }
        }

        /// <summary>SuppressCancellationThrow hands the cancellation back as a value: this await throws none.</summary>
        public async UniTask<Result<int, string>> CancellationAsAValue(CancellationToken token)
        {
            try
            {
                var (canceled, value) = await LoadAsync(token).SuppressCancellationThrow();
                return canceled ? "canceled" : Result<int, string>.Success(value);
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        /// <summary>Throwing another exception turns the cancellation into a failure.</summary>
        public async UniTask<int> ReportedWhenItThrowsAnotherException(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception e) // expect NOPE002
            {
                throw new InvalidOperationException("load", e);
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

        /// <summary>The filter of the first clause takes every cancellation, so none reaches the second.</summary>
        public async UniTask<Result<int, string>> FilterForEveryCancellationFirst(CancellationToken token)
        {
            try
            {
                return await LoadAsync(token);
            }
            catch (Exception e) when (e is OperationCanceledException)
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
