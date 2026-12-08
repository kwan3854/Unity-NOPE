using System;
using System.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using UnityEngine;

#if NOPE_UNITASK
using Cysharp.Threading.Tasks;
#endif

namespace NOPE.Tests.ResultTests
{
    [TestFixture]
    public class Result_Finally_Tests
    {
#if NOPE_UNITASK
        //--------------------------------------------------------------------------
        // 2) UniTask 버전 Finally 테스트
        //--------------------------------------------------------------------------

        //====================== 동기 Result + 비동기 finalFunc =====================

        [Test]
        public async Task Finally_UniTask_SyncResult_AsyncFinalFunc_Success()
        {
            // Arrange
            var result = Result<int, string>.Success(100);

            // Act
            var finalValue = await result.Finally(async finalResult =>
            {
                await UniTask.DelayFrame(1);
                Assert.IsTrue(finalResult.IsSuccess);
                Assert.AreEqual(100, finalResult.Value);
                return $"AsyncFinal({finalResult.Value})";
            });

            // Assert
            Assert.AreEqual("AsyncFinal(100)", finalValue);
        }

        [Test]
        public async Task Finally_UniTask_SyncResult_AsyncFinalFunc_Failure()
        {
            // Arrange
            var result = Result<int, string>.Failure("Failure msg");

            // Act
            var finalValue = await result.Finally(async finalResult =>
            {
                await UniTask.DelayFrame(1);
                Assert.IsTrue(finalResult.IsFailure);
                Assert.AreEqual("Failure msg", finalResult.Error);
                return "Final from failure";
            });

            // Assert
            Assert.AreEqual("Final from failure", finalValue);
        }

        //====================== 비동기 Result + 동기 finalFunc =====================

        [Test]
        public async Task Finally_UniTask_AsyncResult_SyncFinalFunc_Success()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(999));

            // Act
            var finalValue = await asyncResult.Finally(finalResult =>
            {
                Assert.IsTrue(finalResult.IsSuccess);
                Assert.AreEqual(999, finalResult.Value);
                return "Sync final!";
            });

            // Assert
            Assert.AreEqual("Sync final!", finalValue);
        }

        [Test]
        public async Task Finally_UniTask_AsyncResult_SyncFinalFunc_Failure()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Async fail"));

            // Act
            var finalValue = await asyncResult.Finally(finalResult =>
            {
                Assert.IsTrue(finalResult.IsFailure);
                Assert.AreEqual("Async fail", finalResult.Error);
                return "Got failure in final";
            });

            // Assert
            Assert.AreEqual("Got failure in final", finalValue);
        }

        //====================== 비동기 Result + 비동기 finalFunc =====================

        [Test]
        public async Task Finally_UniTask_AsyncResult_AsyncFinalFunc_Success()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(50));

            // Act
            var finalValue = await asyncResult.Finally(async finalResult =>
            {
                await UniTask.DelayFrame(1);
                Assert.IsTrue(finalResult.IsSuccess);
                return $"Async final with {finalResult.Value}";
            });

            // Assert
            Assert.AreEqual("Async final with 50", finalValue);
        }

        [Test]
        public async Task Finally_UniTask_AsyncResult_AsyncFinalFunc_Failure()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("UniTask failure"));

            // Act
            var finalValue = await asyncResult.Finally(async finalResult =>
            {
                await UniTask.DelayFrame(1);
                Assert.IsTrue(finalResult.IsFailure);
                return "Handled failure in final";
            });

            // Assert
            Assert.AreEqual("Handled failure in final", finalValue);
        }

        [Test]
        public async Task Finally_UniTask_finalFuncThrows_ShouldThrowException()
        {
            // Arrange
            var result = Result<int, string>.Success(1);
            var exception = new InvalidOperationException("Boom!");
            // Act & Assert

            try
            {
                var someValue = await result.Finally(async _ =>
                {
                    await UniTask.DelayFrame(1);
                    throw exception;

                    // fake return value
#pragma warning disable CS0162 // 접근할 수 없는 코드가 있습니다.
                    return 0;
#pragma warning restore CS0162 // 접근할 수 없는 코드가 있습니다.
                });
            }
            catch (Exception e)
            {
                Assert.IsInstanceOf<InvalidOperationException>(e);
                Assert.AreEqual(exception, e);
            }
        }

#endif // NOPE_UNITASK

    }
}