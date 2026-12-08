using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using System;

#if NOPE_UNITASK
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
#endif

namespace NOPE.Tests.MaybeTests
{
    [TestFixture]
    public class Maybe_ToResult_Tests
    {
        #region UniTask Tests

#if NOPE_UNITASK
        [Test]
        public async Task ToResult_UniTask_WithValue_ReturnsSuccessResult()
        {
            var asyncMaybe = UniTask.FromResult(Maybe<int>.From(42));
            var error = "No value";
            
            var result = await asyncMaybe.ToResult(error);
            
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(42, result.Value);
        }

        [Test]
        public async Task ToResult_UniTask_WithoutValue_ReturnsFailureResult()
        {
            var asyncMaybe = UniTask.FromResult(Maybe<int>.None);
            var error = "No value";
            
            var result = await asyncMaybe.ToResult(error);
            
            Assert.IsTrue(result.IsFailure);
            Assert.AreEqual(error, result.Error);
        }

        [Test]
        public async Task ToResult_UniTask_WithValue_DifferentTypes()
        {
            var asyncMaybe = UniTask.FromResult(Maybe<string>.From("Hello"));
            var error = 404;
            
            var result = await asyncMaybe.ToResult(error);
            
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual("Hello", result.Value);
        }

        [Test]
        public async Task ToResult_UniTask_WithoutValue_DifferentTypes()
        {
            var asyncMaybe = UniTask.FromResult(Maybe<string>.None);
            var error = 404;
            
            var result = await asyncMaybe.ToResult(error);
            
            Assert.IsTrue(result.IsFailure);
            Assert.AreEqual(404, result.Error);
        }

        [Test]
        public async Task ToResult_UniTask_WithValue_ComplexErrorType()
        {
            var asyncMaybe = UniTask.FromResult(Maybe<int>.From(42));
            var error = new Exception("No value");
            
            var result = await asyncMaybe.ToResult(error);
            
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(42, result.Value);
        }

        [Test]
        public async Task ToResult_UniTask_WithoutValue_ComplexErrorType()
        {
            var asyncMaybe = UniTask.FromResult(Maybe<int>.None);
            var error = new Exception("No value");
            
            var result = await asyncMaybe.ToResult(error);
            
            Assert.IsTrue(result.IsFailure);
            Assert.AreEqual(error, result.Error);
            Assert.AreEqual("No value", result.Error.Message);
        }

        [Test]
        public async Task ToResult_UniTask_ChainedOperations()
        {
            var asyncMaybe = UniTask.FromResult(Maybe<int>.From(42));
            
            var result = await asyncMaybe
                .ToResult("Initial error");
            
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(42, result.Value);
        }

        [Test]
        public async Task ToResult_UniTask_DelayedExecution()
        {
            var asyncMaybe = UniTask.Create(async () =>
            {
                await UniTask.Delay(10);
                return Maybe<int>.From(42);
            });
            
            var result = await asyncMaybe.ToResult("No value");
            
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(42, result.Value);
        }
#endif

        #endregion

        #region Awaitable Tests

        #endregion
    }
}