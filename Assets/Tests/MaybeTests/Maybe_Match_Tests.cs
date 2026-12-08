using System.Collections;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NOPE.Tests.MaybeTests
{
    /// <summary>
    /// Maybe의 Match 확장 메서드에 대한 유닛 테스트입니다.
    /// </summary>
    [TestFixture]
    public class Maybe_Match_Tests
    {
        #region 동기 테스트

        [Test]
        public void Match_WithValue_InvokesOnValueAndReturnsResult()
        {
            // Arrange
            var maybe = Maybe<int>.From(10);

            // Act
            var result = maybe.Match(x => "Has " + x, () => "None");

            // Assert
            Assert.AreEqual("Has 10", result, "Maybe에 값이 있을 때 onValue가 호출되어야 합니다.");
        }

        [Test]
        public void Match_WithNone_InvokesOnNoneAndReturnsResult()
        {
            // Arrange
            var maybe = Maybe<int>.None;

            // Act
            var result = maybe.Match(x => "Has " + x, () => "None");

            // Assert
            Assert.AreEqual("None", result, "Maybe가 None일 때 onNone가 호출되어야 합니다.");
        }

        #endregion

#if NOPE_UNITASK
        #region UniTask 기반 비동기 테스트

        // onValue: 동기, onNone: 비동기
        [UnityTest]
        public IEnumerator Match_UniTask_OnValueSyncOnNoneAsync_ReturnsOnValue() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.From(5);

            // Act
            var result = await maybe.Match(x => "Value " + x, async () =>
            {
                await UniTask.Yield();
                return "NoneAsync";
            });

            // Assert
            Assert.AreEqual("Value 5", result, "Maybe에 값이 있을 때 동기 onValue가 호출되어야 합니다.");
        });

        [UnityTest]
        public IEnumerator Match_UniTask_OnValueSyncOnNoneAsync_ReturnsOnNoneAsync() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.None;

            // Act
            var result = await maybe.Match(x => "Value " + x, async () =>
            {
                await UniTask.Yield();
                return "NoneAsync";
            });

            // Assert
            Assert.AreEqual("NoneAsync", result, "Maybe가 None일 때 비동기 onNoneAsync가 호출되어야 합니다.");
        });

        // onValue: 비동기, onNone: 동기
        [UnityTest]
        public IEnumerator Match_UniTask_OnValueAsyncOnNoneSync_ReturnsOnValueAsync() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.From(7);

            // Act
            var result = await maybe.Match(async x =>
            {
                await UniTask.Yield();
                return "AsyncValue " + x;
            }, () => "NoneSync");

            // Assert
            Assert.AreEqual("AsyncValue 7", result, "Maybe에 값이 있을 때 비동기 onValueAsync가 호출되어야 합니다.");
        });

        [UnityTest]
        public IEnumerator Match_UniTask_OnValueAsyncOnNoneSync_ReturnsOnNoneSync() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.None;

            // Act
            var result = await maybe.Match(async x =>
            {
                await UniTask.Yield();
                return "AsyncValue " + x;
            }, () => "NoneSync");

            // Assert
            Assert.AreEqual("NoneSync", result, "Maybe가 None일 때 동기 onNone가 호출되어야 합니다.");
        });

        // onValue: 비동기, onNone: 비동기
        [UnityTest]
        public IEnumerator Match_UniTask_OnValueAsyncOnNoneAsync_ReturnsOnValueAsync() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.From(12);

            // Act
            var result = await maybe.Match(async x =>
            {
                await UniTask.Yield();
                return "AsyncValue " + x;
            }, async () =>
            {
                await UniTask.Yield();
                return "AsyncNone";
            });

            // Assert
            Assert.AreEqual("AsyncValue 12", result, "Maybe에 값이 있을 때 비동기 onValueAsync가 호출되어야 합니다.");
        });

        [UnityTest]
        public IEnumerator Match_UniTask_OnValueAsyncOnNoneAsync_ReturnsOnNoneAsync() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.None;

            // Act
            var result = await maybe.Match(async x =>
            {
                await UniTask.Yield();
                return "AsyncValue " + x;
            }, async () =>
            {
                await UniTask.Yield();
                return "AsyncNone";
            });

            // Assert
            Assert.AreEqual("AsyncNone", result, "Maybe가 None일 때 비동기 onNoneAsync가 호출되어야 합니다.");
        });

        // UniTask<Maybe<T>> asyncMaybe 소스
        [UnityTest]
        public IEnumerator Match_UniTask_FromAsyncMaybe_OnValue_ReturnsOnValue() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var asyncMaybe = UniTask.FromResult(Maybe<int>.From(20));

            // Act
            var result = await asyncMaybe.Match(x => "FromAsync " + x, () => "None");

            // Assert
            Assert.AreEqual("FromAsync 20", result, "UniTask 소스에서 값이 있을 때 onValue가 호출되어야 합니다.");
        });

        [UnityTest]
        public IEnumerator Match_UniTask_FromAsyncMaybe_OnNone_ReturnsOnNone() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var asyncMaybe = UniTask.FromResult(Maybe<int>.None);

            // Act
            var result = await asyncMaybe.Match(x => "FromAsync " + x, () => "None");

            // Assert
            Assert.AreEqual("None", result, "UniTask 소스에서 None일 때 onNone가 호출되어야 합니다.");
        });

        #endregion
#endif // NOPE_UNITASK

    }
}