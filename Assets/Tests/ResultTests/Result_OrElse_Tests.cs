using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using System;

#if NOPE_UNITASK
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
#endif

namespace NOPE.Tests.ResultTests
{
    [TestFixture]
    public class Result_OrElse_Tests
    {
        #region UniTask Tests

#if NOPE_UNITASK
        [Test]
        public async Task OrElse_UniTask_Sync_Success_ReturnsOriginalResult()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(42));
            
            var final = await asyncResult.OrElse(() => Result<int, string>.Success(100));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task OrElse_UniTask_Sync_Failure_CallsFallbackFunction()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error"));
            
            var final = await asyncResult.OrElse(() => Result<int, string>.Success(100));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }

        [Test]
        public async Task OrElse_Sync_UniTask_Success_ReturnsOriginalResult()
        {
            var result = Result<int, string>.Success(42);
            
            var final = await result.OrElse(() => UniTask.FromResult(Result<int, string>.Success(100)));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task OrElse_Sync_UniTask_Failure_CallsFallbackFunction()
        {
            var result = Result<int, string>.Failure("Error");
            
            var final = await result.OrElse(() => UniTask.FromResult(Result<int, string>.Success(100)));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }

        [Test]
        public async Task OrElse_UniTask_UniTask_Success_ReturnsOriginalResult()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(42));
            
            var final = await asyncResult.OrElse(() => UniTask.FromResult(Result<int, string>.Success(100)));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task OrElse_UniTask_UniTask_Failure_CallsFallbackFunction()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error"));
            
            var final = await asyncResult.OrElse(() => UniTask.FromResult(Result<int, string>.Success(100)));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }

        [Test]
        public async Task OrElse_UniTask_FallbackNotExecutedWhenSuccess()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(42));
            var fallbackExecuted = false;
            
            var final = await asyncResult.OrElse(() =>
            {
                fallbackExecuted = true;
                return UniTask.FromResult(Result<int, string>.Success(100));
            });
            
            Assert.IsFalse(fallbackExecuted);
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task OrElse_Sync_UniTask_FallbackNotExecutedWhenSuccess()
        {
            var result = Result<int, string>.Success(42);
            var fallbackExecuted = false;
            
            var final = await result.OrElse(() =>
            {
                fallbackExecuted = true;
                return UniTask.FromResult(Result<int, string>.Success(100));
            });
            
            Assert.IsFalse(fallbackExecuted);
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task OrElse_UniTask_ChainedOperations()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error1"));
            
            var final = await asyncResult
                .OrElse(() => Result<int, string>.Failure("Error2"))
                .OrElse(() => UniTask.FromResult(Result<int, string>.Success(42)));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task OrElse_UniTask_DelayedExecution()
        {
            var asyncResult = UniTask.Run(async () =>
            {
                await UniTask.Delay(10);
                return Result<int, string>.Failure("Error");
            });
            
            var final = await asyncResult.OrElse(() => Result<int, string>.Success(100));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }

        [Test]
        public async Task OrElse_UniTask_AsyncFallbackDelayed()
        {
            var result = Result<int, string>.Failure("Error");
            
            var final = await result.OrElse(() => UniTask.Run(async () =>
            {
                await UniTask.Delay(10);
                return Result<int, string>.Success(100);
            }));
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }
#endif

        #endregion
    }
}