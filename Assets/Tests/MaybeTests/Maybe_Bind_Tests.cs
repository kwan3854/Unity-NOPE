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
    /// Maybe의 Bind 확장 메서드에 대한 유닛 테스트입니다.
    /// </summary>
    [TestFixture]
    public class Maybe_Bind_Tests
    {
        #region 동기 테스트

        [Test]
        public void Bind_ReturnsBinderResult_WhenMaybeHasValue()
        {
            // Arrange
            var maybe = Maybe<int>.From(10);
            bool binderCalled = false;
            Func<int, Maybe<string>> binder = x =>
            {
                binderCalled = true;
                return Maybe<string>.From("Number " + x);
            };

            // Act
            var result = maybe.Bind(binder);

            // Assert
            Assert.IsTrue(binderCalled, "Binder should be called when maybe has a value.");
            Assert.IsTrue(result.HasValue, "Result should have a value.");
            Assert.AreEqual("Number 10", result.Value);
        }

        [Test]
        public void Bind_ReturnsNone_WhenMaybeIsNone()
        {
            // Arrange
            var maybe = Maybe<int>.None;
            bool binderCalled = false;
            Func<int, Maybe<string>> binder = x =>
            {
                binderCalled = true;
                return Maybe<string>.From("Number " + x);
            };

            // Act
            var result = maybe.Bind(binder);

            // Assert
            Assert.IsFalse(binderCalled, "Binder should not be called when maybe is None.");
            Assert.IsFalse(result.HasValue, "Result should be None.");
            Assert.Throws<InvalidOperationException>(() => { var _ = result.Value; },
                "Accessing Value on a None result should throw an exception.");
        }

        #endregion

#if NOPE_UNITASK
        #region UniTask 기반 비동기 테스트

        // 1. Bind(this Maybe<T> maybe, Func<T, UniTask<Maybe<TNew>>> asyncBinder)
        [UnityTest]
        public IEnumerator BindAsync_MaybeHasValue_ReturnsBinderResult() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.From(20);
            bool binderCalled = false;
            Func<int, UniTask<Maybe<string>>> asyncBinder = async x =>
            {
                binderCalled = true;
                await UniTask.Yield();
                return Maybe<string>.From("Value " + x);
            };

            // Act
            var result = await maybe.Bind(asyncBinder);

            // Assert
            Assert.IsTrue(binderCalled, "Async binder should be called when maybe has a value.");
            Assert.IsTrue(result.HasValue, "Result should have a value.");
            Assert.AreEqual("Value 20", result.Value);
        });

        [UnityTest]
        public IEnumerator BindAsync_MaybeIsNone_ReturnsNone() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var maybe = Maybe<int>.None;
            bool binderCalled = false;
            Func<int, UniTask<Maybe<string>>> asyncBinder = async x =>
            {
                binderCalled = true;
                await UniTask.Yield();
                return Maybe<string>.From("Value " + x);
            };

            // Act
            var result = await maybe.Bind(asyncBinder);

            // Assert
            Assert.IsFalse(binderCalled, "Async binder should not be called when maybe is None.");
            Assert.IsFalse(result.HasValue, "Result should be None.");
        });

        // 2. Bind(this UniTask<Maybe<T>> asyncMaybe, Func<T, Maybe<TNew>> binder)
        [UnityTest]
        public IEnumerator BindAsync_FromUniTask_WithSyncBinder_ReturnsBinderResult() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var asyncMaybe = UniTask.FromResult(Maybe<int>.From(30));
            bool binderCalled = false;
            Func<int, Maybe<string>> binder = x =>
            {
                binderCalled = true;
                return Maybe<string>.From("Sync " + x);
            };

            // Act
            var result = await asyncMaybe.Bind(binder);

            // Assert
            Assert.IsTrue(binderCalled, "Sync binder should be called when using async source.");
            Assert.IsTrue(result.HasValue, "Result should have a value.");
            Assert.AreEqual("Sync 30", result.Value);
        });

        // 3. Bind(this UniTask<Maybe<T>> asyncMaybe, Func<T, UniTask<Maybe<TNew>>> asyncBinder)
        [UnityTest]
        public IEnumerator BindAsync_FromUniTask_WithAsyncBinder_ReturnsBinderResult() => UniTask.ToCoroutine(async () =>
        {
            // Arrange
            var asyncMaybe = UniTask.FromResult(Maybe<int>.From(40));
            bool binderCalled = false;
            Func<int, UniTask<Maybe<string>>> asyncBinder = async x =>
            {
                binderCalled = true;
                await UniTask.Yield();
                return Maybe<string>.From("Async " + x);
            };

            // Act
            var result = await asyncMaybe.Bind(asyncBinder);

            // Assert
            Assert.IsTrue(binderCalled, "Async binder should be called when using async source.");
            Assert.IsTrue(result.HasValue, "Result should have a value.");
            Assert.AreEqual("Async 40", result.Value);
        });

        #endregion
#endif

    }
}
