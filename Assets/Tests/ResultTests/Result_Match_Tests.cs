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
    public class Result_Match_Tests
    {
        //--------------------------------------------------------------------------
        // 1) 동기 Match 테스트
        //--------------------------------------------------------------------------

        [Test]
        public void Match_Sync_Success_ShouldCallOnSuccessAndReturnValue()
        {
            // Arrange
            var result = Result<int, string>.Success(42);

            // Act
            var matched = result.Match(
                onSuccess: val => $"SuccessVal: {val}",
                onFailure: err => $"Failure: {err}"
            );

            // Assert
            Assert.AreEqual("SuccessVal: 42", matched);
        }

        [Test]
        public void Match_Sync_Failure_ShouldCallOnFailureAndReturnValue()
        {
            // Arrange
            var result = Result<int, string>.Failure("Some Error");

            // Act
            var matched = result.Match(
                onSuccess: val => $"SuccessVal: {val}",
                onFailure: err => $"Failure: {err}"
            );

            // Assert
            Assert.AreEqual("Failure: Some Error", matched);
        }

        [Test]
        public void Match_Sync_Success_OnSuccessThrows_ShouldBubbleException()
        {
            // Arrange
            var result = Result<int, string>.Success(10);

            // Act & Assert
            try
            {
                var _ = result.Match<int, string, string>(
                    onSuccess: val => throw new InvalidOperationException("Boom!"),
                    onFailure: err => "NotUsed"
                );
            }
            catch (Exception ex)
            {
                Assert.IsInstanceOf<InvalidOperationException>(ex);
                Assert.AreEqual("Boom!", ex.Message);
            }
        }

        [Test]
        public void Match_Sync_Failure_OnFailureThrows_ShouldBubbleException()
        {
            // Arrange
            var result = Result<int, string>.Failure("FailMsg");

            // Act & Assert
            try
            {
                var _ = result.Match<int, string, string>(
                    onSuccess: val => "NotUsed",
                    onFailure: err => throw new ArgumentException("Fail thrown!")
                );
            }
            catch (Exception ex)
            {
                Assert.IsInstanceOf<ArgumentException>(ex);
                Assert.AreEqual("Fail thrown!", ex.Message);
            }
        }

#if NOPE_UNITASK
        //--------------------------------------------------------------------------
        // 2) UniTask 버전 Match 테스트
        //--------------------------------------------------------------------------

        //================== 동기 Result + onSuccess(동기), onFailure(비동기) ==================

        [Test]
        public async Task Match_UniTask_SyncResult_SyncOnSuccess_AsyncOnFailure_SuccessCase()
        {
            // Arrange
            var result = Result<int, string>.Success(123);

            // Act
            var matched = await result.Match(
                onSuccess: val => $"OK {val}",
                onFailureAsync: async err =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(10));
                    return $"FAIL {err}";
                }
            );

            // Assert
            Assert.AreEqual("OK 123", matched);
        }

        [Test]
        public async Task Match_UniTask_SyncResult_SyncOnSuccess_AsyncOnFailure_FailureCase()
        {
            // Arrange
            var result = Result<int, string>.Failure("ErrX");

            // Act
            var matched = await result.Match(
                onSuccess: val => $"OK {val}",
                onFailureAsync: async err =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(10));
                    return $"FAIL {err}";
                }
            );

            // Assert
            Assert.AreEqual("FAIL ErrX", matched);
        }

        [Test]
        public async Task Match_UniTask_SyncResult_SyncOnSuccess_AsyncOnFailure_FailureFuncThrows()
        {
            // Arrange
            var result = Result<int, string>.Failure("ErrY");

            // Act & Assert
            try
            {
                var _ = await result.Match(
                    onSuccess: val => $"OK {val}",
                    onFailureAsync: async err =>
                    {
                        await UniTask.Delay(TimeSpan.FromMilliseconds(10));
                        throw new InvalidOperationException($"Boom {err}");
                    }
                );
            }
            catch (Exception ex)
            {
                Assert.IsInstanceOf<InvalidOperationException>(ex);
                Assert.AreEqual("Boom ErrY", ex.Message);
            }
        }

        //================== 동기 Result + onSuccess(비동기), onFailure(동기) ==================

        [Test]
        public async Task Match_UniTask_SyncResult_AsyncOnSuccess_SyncOnFailure_SuccessCase()
        {
            // Arrange
            var result = Result<int, string>.Success(999);

            // Act
            var matched = await result.Match(
                onSuccessAsync: async val =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(10));
                    return $"OK {val}";
                },
                onFailure: err => $"FAIL {err}"
            );

            // Assert
            Assert.AreEqual("OK 999", matched);
        }

        [Test]
        public async Task Match_UniTask_SyncResult_AsyncOnSuccess_SyncOnFailure_FailureCase()
        {
            // Arrange
            var result = Result<int, string>.Failure("ErrZ");

            // Act
            var matched = await result.Match(
                onSuccessAsync: async val =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(10));
                    return $"OK {val}";
                },
                onFailure: err => $"FAIL {err}"
            );

            // Assert
            Assert.AreEqual("FAIL ErrZ", matched);
        }

        [Test]
        public async Task Match_UniTask_SyncResult_AsyncOnSuccess_SyncOnFailure_SuccessFuncThrows()
        {
            // Arrange
            var result = Result<int, string>.Success(111);

            // Act & Assert
            try
            {
                var _ = await result.Match(
                    onSuccessAsync: async val =>
                    {
                        await UniTask.Delay(TimeSpan.FromMilliseconds(10));
                        throw new Exception("Boom2");
                    },
                    onFailure: err => $"FAIL {err}"
                );
            }
            catch (Exception ex)
            {
                Assert.AreEqual("Boom2", ex.Message);
            }
        }

        //================== 동기 Result + onSuccess(비동기), onFailure(비동기) ==================

        [Test]
        public async Task Match_UniTask_SyncResult_AsyncBoth_SuccessCase()
        {
            // Arrange
            var result = Result<int, string>.Success(321);

            // Act
            var matched = await result.Match(
                onSuccessAsync: async val =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                    return $"Async OK {val}";
                },
                onFailureAsync: async err =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                    return $"Async FAIL {err}";
                }
            );

            // Assert
            Assert.AreEqual("Async OK 321", matched);
        }

        [Test]
        public async Task Match_UniTask_SyncResult_AsyncBoth_FailureCase()
        {
            // Arrange
            var result = Result<int, string>.Failure("AnotherErr");

            // Act
            var matched = await result.Match(
                onSuccessAsync: async val =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                    return $"Async OK {val}";
                },
                onFailureAsync: async err =>
                {
                    await UniTask.Delay(TimeSpan.FromMilliseconds(5));
                    return $"Async FAIL {err}";
                }
            );

            // Assert
            Assert.AreEqual("Async FAIL AnotherErr", matched);
        }

        //================== 비동기 Result (UniTask<Result<>>) + 동/비동기 핸들러 ==================

        [Test]
        public async Task Match_UniTask_AsyncResult_SyncHandlers_SuccessCase()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(77));

            // Act
            var matched = await asyncResult.Match(
                onSuccess: val => $"OK {val}",
                onFailure: err => $"Fail {err}"
            );

            // Assert
            Assert.AreEqual("OK 77", matched);
        }

        [Test]
        public async Task Match_UniTask_AsyncResult_SyncHandlers_FailureCase()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Failure("Err777"));

            // Act
            var matched = await asyncResult.Match(
                onSuccess: val => $"OK {val}",
                onFailure: err => $"Fail {err}"
            );

            // Assert
            Assert.AreEqual("Fail Err777", matched);
        }

        [Test]
        public async Task Match_UniTask_AsyncResult_SyncHandlers_SuccessFuncThrows()
        {
            // Arrange
            var asyncResult = UniTask.FromResult(Result<int, string>.Success(77));

            // Act & Assert
            try
            {
                var _ = await asyncResult.Match(
                    onSuccess: val => throw new InvalidOperationException("Boom3"),
                    onFailure: err => $"Fail {err}"
                );
            }
            catch (Exception ex)
            {
                Assert.AreEqual("Boom3", ex.Message);
            }
        }

        // 추가로 onFailureAsync, onSuccessAsync 등 다른 조합은 위 패턴과 동일하므로 생략 or 추가 가능

#endif // NOPE_UNITASK

    }
}