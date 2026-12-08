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
    public class Result_MapError_Tests
    {
#if NOPE_UNITASK
        //--------------------------------------------------------------------------
        // 2) UniTask 버전 MapError 테스트
        //--------------------------------------------------------------------------

        //===================== 동기 Result + 비동기 errorSelectorAsync =====================

        [Test]
        public async Task MapError_UniTask_SyncResult_AsyncErrorSelector_SuccessRemainsSuccess()
        {
            // Arrange
            var original = Result<int, string>.Success(42);

            // Act
            var mapped = await original.MapError(async err =>
            {
                await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                return err.Length; // E2 = int
            });

            // Assert
            Assert.IsTrue(mapped.IsSuccess);
            Assert.AreEqual(42, mapped.Value);
        }

        [Test]
        public async Task MapError_UniTask_SyncResult_AsyncErrorSelector_FailureTransformsError()
        {
            // Arrange
            var original = Result<int, string>.Failure("Fail me");

            // Act
            var mapped = await original.MapError(async err =>
            {
                await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                return err.Length;
            });

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("Fail me".Length, mapped.Error);
        }

        [Test]
        public async Task MapError_UniTask_SyncResult_AsyncErrorSelector_IfSelectorThrowsShouldBubbleUp()
        {
            // Arrange
            var original = Result<int, string>.Failure("Fail!!");

            // Act & Assert
            try
            {
                await original.MapError(async err =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                    throw new InvalidOperationException("Boom1");
                    
                    // fake return
#pragma warning disable CS0162 // Unreachable code detected
                    return 0;
#pragma warning restore CS0162 // Unreachable code detected
                });
                Assert.Fail("expected InvalidOperationException from the awaited task");
            }
            catch (InvalidOperationException e)
            {
                Assert.IsInstanceOf<InvalidOperationException>(e);
                Assert.AreEqual("Boom1", e.Message);
            }
        }

        //===================== 비동기 Result + 동기 errorSelector =====================

        [Test]
        public async Task MapError_UniTask_AsyncResult_SyncErrorSelector_SuccessRemainsSuccess()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(10));

            // Act
            var mapped = await asyncResult.MapError(err => err.Length);

            // Assert
            Assert.IsTrue(mapped.IsSuccess);
            Assert.AreEqual(10, mapped.Value);
        }

        [Test]
        public async Task MapError_UniTask_AsyncResult_SyncErrorSelector_FailureTransformsError()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error!!"));

            // Act
            var mapped = await asyncResult.MapError(err => err.Length);

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("Error!!".Length, mapped.Error);
        }

        [Test]
        public async Task MapError_UniTask_AsyncResult_SyncErrorSelector_Throws()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("??"));

            // Act & Assert
            try
            {
                await asyncResult.MapError(err =>
                {
                    throw new FormatException("Boom2");
                    
                    // fake return
#pragma warning disable CS0162 // 접근할 수 없는 코드가 있습니다.
                    return 0;
#pragma warning restore CS0162 // 접근할 수 없는 코드가 있습니다.
                });
                Assert.Fail("expected FormatException from the awaited task");
            }
            catch (FormatException e)
            {
                Assert.IsInstanceOf<FormatException>(e);
                Assert.AreEqual("Boom2", e.Message);
            }
        }

        //===================== 비동기 Result + 비동기 errorSelectorAsync =====================

        [Test]
        public async Task MapError_UniTask_AsyncResult_AsyncErrorSelector_SuccessRemainsSuccess()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(999));

            // Act
            var mapped = await asyncResult.MapError(async err =>
            {
                await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                return err.Length;
            });

            // Assert
            Assert.IsTrue(mapped.IsSuccess);
            Assert.AreEqual(999, mapped.Value);
        }

        [Test]
        public async Task MapError_UniTask_AsyncResult_AsyncErrorSelector_FailureTransformsError()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("OtherFailure"));

            // Act
            var mapped = await asyncResult.MapError(async err =>
            {
                await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                return err.Length;
            });

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("OtherFailure".Length, mapped.Error);
        }

        [Test]
        public async Task MapError_UniTask_AsyncResult_AsyncErrorSelector_Throws()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("X"));

            // Act & Assert
            try
            {
                await asyncResult.MapError(async err =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                    throw new InvalidOperationException("Boom3");
                    
                    // fake return
#pragma warning disable CS0162 // Unreachable code detected
                    return 0;
#pragma warning restore CS0162 // Unreachable code detected
                });
                Assert.Fail("expected InvalidOperationException from the awaited task");
            }
            catch (InvalidOperationException e)
            {
                Assert.IsInstanceOf<InvalidOperationException>(e);
                Assert.AreEqual("Boom3", e.Message);
            }
        }
#endif // NOPE_UNITASK

    }
}