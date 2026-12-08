using System;
using System.Collections;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NOPE.Tests.MaybeTests
{
    /// <summary>
    /// MaybeUtilExtensions (GetValueOrThrow, GetValueOrDefault, Or) 메서드에 대한 유닛 테스트입니다.
    /// </summary>
    public class Maybe_UtilExtensions_Tests
    {
#if NOPE_UNITASK
        #region UniTask 기반 비동기 테스트

        [UnityTest]
        public IEnumerator GetValueOrThrow_UniTask_WithValue_ReturnsValue() =>
            UniTask.ToCoroutine(async () =>
            {
                // Arrange
                var asyncMaybe = UniTask.FromResult(Maybe<int>.From(111));

                // Act
                int value = await asyncMaybe.GetValueOrThrow();

                // Assert
                Assert.AreEqual(111, value);
            });

        [UnityTest]
        public IEnumerator GetValueOrDefault_UniTask_WithValue_ReturnsValue() =>
            UniTask.ToCoroutine(async () =>
            {
                // Arrange
                var asyncMaybe = UniTask.FromResult(Maybe<string>.From("AsyncHello"));

                // Act
                string value = await asyncMaybe.GetValueOrDefault("AsyncDefault");

                // Assert
                Assert.AreEqual("AsyncHello", value);
            });

        [UnityTest]
        public IEnumerator GetValueOrDefault_UniTask_WithNone_ReturnsProvidedDefault() =>
            UniTask.ToCoroutine(async () =>
            {
                // Arrange
                var asyncMaybe = UniTask.FromResult(Maybe<string>.None);

                // Act
                string value = await asyncMaybe.GetValueOrDefault("FallbackAsync");

                // Assert
                Assert.AreEqual("FallbackAsync", value);
            });

        [UnityTest]
        public IEnumerator Or_UniTask_WithValue_ReturnsOriginalMaybe() =>
            UniTask.ToCoroutine(async () =>
            {
                // Arrange
                var asyncMaybe = UniTask.FromResult(Maybe<int>.From(222));
                var fallback = Maybe<int>.From(333);

                // Act
                var result = await asyncMaybe.Or(fallback);

                // Assert
                Assert.IsTrue(result.HasValue);
                Assert.AreEqual(222, result.Value);
            });

        [UnityTest]
        public IEnumerator Or_UniTask_WithNone_ReturnsFallbackMaybe() =>
            UniTask.ToCoroutine(async () =>
            {
                // Arrange
                var asyncMaybe = UniTask.FromResult(Maybe<int>.None);
                var fallback = Maybe<int>.From(333);

                // Act
                var result = await asyncMaybe.Or(fallback);

                // Assert
                Assert.IsTrue(result.HasValue);
                Assert.AreEqual(333, result.Value);
            });

        [UnityTest]
        public IEnumerator Or_UniTask_WithValue_FallbackValue_ReturnsOriginalMaybe() =>
            UniTask.ToCoroutine(async () =>
            {
                // Arrange
                var asyncMaybe = UniTask.FromResult(Maybe<int>.From(444));

                // Act
                var result = await asyncMaybe.Or(555);

                // Assert
                Assert.IsTrue(result.HasValue);
                Assert.AreEqual(444, result.Value);
            });

        [UnityTest]
        public IEnumerator Or_UniTask_WithNone_FallbackValue_ReturnsMaybeFromFallbackValue() =>
            UniTask.ToCoroutine(async () =>
            {
                // Arrange
                var asyncMaybe = UniTask.FromResult(Maybe<int>.None);

                // Act
                var result = await asyncMaybe.Or(555);

                // Assert
                Assert.IsTrue(result.HasValue);
                Assert.AreEqual(555, result.Value);
            });

        #endregion
#endif // NOPE_UNITASK

    }
}