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
    public class Result_MapSafe_Tests
    {
        //--------------------------------------------------------------------------
        // 1) 동기 버전 MapSafe 테스트
        //--------------------------------------------------------------------------

        [Test]
        public void MapSafe_Sync_Success_ShouldMapValue()
        {
            // Arrange
            var original = Result<int, string>.Success(10);

            // Act
            var mapped = original.MapSafe(
                x => x * 2,
                ex => $"Error from exception: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsSuccess);
            Assert.AreEqual(20, mapped.Value);
        }

        [Test]
        public void MapSafe_Sync_Success_IfSelectorThrowsException_ShouldReturnFailureWithErrorHandler()
        {
            // Arrange
            var original = Result<int, string>.Success(999);

            // Act
            var mapped = original.MapSafe(
                x =>
                {
                    throw new InvalidOperationException("TestException");
#pragma warning disable CS0162 // Unreachable code detected
                    return x + 1;
#pragma warning restore CS0162 // Unreachable code detected
                },
                ex => $"Caught: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("Caught: TestException", mapped.Error);
        }

        [Test]
        public void MapSafe_Sync_Failure_ShouldReturnOriginalFailureWithoutCallingSelector()
        {
            // Arrange
            var original = Result<int, string>.Failure("Original Error");
            bool selectorCalled = false;

            // Act
            var mapped = original.MapSafe(
                x =>
                {
                    selectorCalled = true;
                    return x + 1;
                },
                ex => $"Never used: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("Original Error", mapped.Error);
            Assert.IsFalse(selectorCalled, "Selector should not be called if original is failure");
        }

#if NOPE_UNITASK
        //--------------------------------------------------------------------------
        // 2) UniTask 버전 MapSafe 테스트
        //--------------------------------------------------------------------------

        //====================== 동기 Result + 비동기 Selector =====================

        [Test]
        public async Task MapSafe_UniTask_SyncResult_AsyncSelector_ShouldMapValueOnSuccess()
        {
            // Arrange
            var original = Result<int, string>.Success(42);

            // Act
            var mapped = await original.MapSafe(
                async x =>
                {
                    await UniTask.Delay(1);
                    return x + 8;
                },
                ex => $"Error: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsSuccess);
            Assert.AreEqual(50, mapped.Value);
        }

        [Test]
        public async Task MapSafe_UniTask_SyncResult_AsyncSelector_IfSelectorThrows_ShouldReturnFailure()
        {
            // Arrange
            var original = Result<int, string>.Success(999);

            // Act
            var mapped = await original.MapSafe(
                async x =>
                {
                    await UniTask.Delay(1);
                    throw new InvalidOperationException("Boom!");
                    
#pragma warning disable CS0162 // Unreachable code detected
                    return x + 1;
#pragma warning restore CS0162 // Unreachable code detected
                },
                ex => $"SelectorFail: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("SelectorFail: Boom!", mapped.Error);
        }

        [Test]
        public async Task MapSafe_UniTask_SyncResult_AsyncSelector_IfOriginalIsFailure_ShouldSkipSelector()
        {
            // Arrange
            var original = Result<int, string>.Failure("UniTask fail");
            bool selectorCalled = false;

            // Act
            var mapped = await original.MapSafe(
                async x =>
                {
                    selectorCalled = true;
                    await UniTask.Delay(1);
                    return x + 1;
                },
                ex => $"ShouldNotUse: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("UniTask fail", mapped.Error);
            Assert.IsFalse(selectorCalled);
        }

        //====================== 비동기 Result + 동기 Selector =====================

        [Test]
        public async Task MapSafe_UniTask_AsyncResult_SyncSelector_ShouldMapValueOnSuccess()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(10));

            // Act
            var mapped = await asyncResult.MapSafe(
                x => x * 3,
                ex => $"Error: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsSuccess);
            Assert.AreEqual(30, mapped.Value);
        }

        [Test]
        public async Task MapSafe_UniTask_AsyncResult_SyncSelector_IfSelectorThrows_ShouldReturnFailure()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(999));

            // Act
            var mapped = await asyncResult.MapSafe(
                x =>
                {
                    throw new InvalidOperationException("Selector broke!");
                    
#pragma warning disable CS0162 // Unreachable code detected
                    return x + 1;
#pragma warning restore CS0162 // Unreachable code detected
                },
                ex => $"CaughtEx: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("CaughtEx: Selector broke!", mapped.Error);
        }

        [Test]
        public async Task MapSafe_UniTask_AsyncResult_SyncSelector_IfOriginalIsFailure_ShouldSkipSelector()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Error in AsyncResult"));
            bool wasCalled = false;

            // Act
            var mapped = await asyncResult.MapSafe(
                x =>
                {
                    wasCalled = true;
                    return x + 2;
                },
                ex => $"Won't Happen: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("Error in AsyncResult", mapped.Error);
            Assert.IsFalse(wasCalled);
        }

        //====================== 비동기 Result + 비동기 Selector =====================

        [Test]
        public async Task MapSafe_UniTask_AsyncResult_AsyncSelector_ShouldMapValueOnSuccess()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(50));

            // Act
            var mapped = await asyncResult.MapSafe(
                async x =>
                {
                    await UniTask.Delay(1);
                    return x + 10;
                },
                ex => $"Ex: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsSuccess);
            Assert.AreEqual(60, mapped.Value);
        }

        [Test]
        public async Task MapSafe_UniTask_AsyncResult_AsyncSelector_IfSelectorThrows_ShouldReturnFailure()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(8));

            // Act
            var mapped = await asyncResult.MapSafe(
                async x =>
                {
                    await UniTask.Delay(1);
                    throw new InvalidOperationException("Map fail!");
                    
#pragma warning disable CS0162 // Unreachable code detected
                    return x + 1;
#pragma warning restore CS0162 // Unreachable code detected
                },
                ex => $"Handled: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("Handled: Map fail!", mapped.Error);
        }

        [Test]
        public async Task MapSafe_UniTask_AsyncResult_AsyncSelector_IfOriginalIsFailure_ShouldSkipSelector()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Async fail v2"));
            bool wasCalled = false;

            // Act
            var mapped = await asyncResult.MapSafe(
                async x =>
                {
                    wasCalled = true;
                    await UniTask.Delay(1);
                    return x + 999;
                },
                ex => $"ShouldNever: {ex.Message}"
            );

            // Assert
            Assert.IsTrue(mapped.IsFailure);
            Assert.AreEqual("Async fail v2", mapped.Error);
            Assert.IsFalse(wasCalled);
        }

#endif // NOPE_UNITASK

    }
}