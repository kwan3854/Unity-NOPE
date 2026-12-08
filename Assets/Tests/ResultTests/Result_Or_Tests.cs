using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using System;
using Cysharp.Threading.Tasks;

#if NOPE_UNITASK
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
#endif

namespace NOPE.Tests.ResultTests
{
    [TestFixture]
    public class Result_Or_Tests
    {
        #region UniTask Tests

#if NOPE_UNITASK
        [Test]
        public async Task Or_UniTask_Sync_Success_ReturnsOriginalResult()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(42));
            var fallback = Result<int, string>.Success(100);
            
            var final = await asyncResult.Or(fallback);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task Or_UniTask_Sync_Failure_ReturnsFallbackResult()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error"));
            var fallback = Result<int, string>.Success(100);
            
            var final = await asyncResult.Or(fallback);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }

        [Test]
        public async Task Or_Sync_UniTask_Success_ReturnsOriginalResult()
        {
            var result = Result<int, string>.Success(42);
            var asyncFallback = UniTask.FromResult(Result<int, string>.Success(100));
            
            var final = await result.Or(asyncFallback);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task Or_Sync_UniTask_Failure_ReturnsFallbackResult()
        {
            var result = Result<int, string>.Failure("Error");
            var asyncFallback = UniTask.FromResult(Result<int, string>.Success(100));
            
            var final = await result.Or(asyncFallback);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }

        [Test]
        public async Task Or_UniTask_UniTask_Success_ReturnsOriginalResult()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(42));
            var asyncFallback = UniTask.FromResult(Result<int, string>.Success(100));
            
            var final = await asyncResult.Or(asyncFallback);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task Or_UniTask_UniTask_Failure_ReturnsFallbackResult()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error"));
            var asyncFallback = UniTask.FromResult(Result<int, string>.Success(100));
            
            var final = await asyncResult.Or(asyncFallback);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }

        [Test]
        public async Task Or_UniTask_BothFailure_ReturnsFallbackFailure()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("First Error"));
            var asyncFallback = UniTask.FromResult(Result<int, string>.Failure("Second Error"));
            
            var final = await asyncResult.Or(asyncFallback);
            
            Assert.IsTrue(final.IsFailure);
            Assert.AreEqual("Second Error", final.Error);
        }

        [Test]
        public async Task Or_UniTask_FallbackNotEvaluatedWhenSuccess()
        {
            var result = Result<int, string>.Success(42);
            var evaluatedFallback = false;
            var asyncFallback = UniTask.Defer(() => UniTask.Run(() =>
            {
                evaluatedFallback = true;
                return Result<int, string>.Success(100);
            }));

            var final = await result.Or(asyncFallback);

            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
            Assert.IsFalse(evaluatedFallback);
        }

        [Test]
        public async Task Or_UniTask_ChainedOperations()
        {
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error1"));
            var asyncFallback1 = UniTask.FromResult(Result<int, string>.Failure("Error2"));
            var fallback2 = Result<int, string>.Success(42);
            
            var final =  (await asyncResult.Or(asyncFallback1)).Or(fallback2);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(42, final.Value);
        }

        [Test]
        public async Task Or_UniTask_DelayedExecution()
        {
            var asyncResult = UniTask.Run(async () =>
            {
                await UniTask.Delay(10);
                return Result<int, string>.Failure("Error");
            });
            var fallback = Result<int, string>.Success(100);
            
            var final = await asyncResult.Or(fallback);
            
            Assert.IsTrue(final.IsSuccess);
            Assert.AreEqual(100, final.Value);
        }
#endif

        #endregion
    }
}