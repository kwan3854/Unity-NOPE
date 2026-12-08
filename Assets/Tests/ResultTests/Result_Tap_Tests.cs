using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NOPE.Tests.ResultTests
{
    /// <summary>
    /// ResultExtensions의 Tap 메서드에 대한 유닛 테스트입니다.
    /// 각 테스트는 결과(Result)가 성공인 경우 액션(또는 비동기 액션)이 실행되고,
    /// 실패인 경우 실행되지 않으며, 항상 동일한 Result가 반환되는지 확인합니다.
    /// </summary>
    [TestFixture]
    public class Result_Tap_Tests
    {
#if NOPE_UNITASK
        // ----------------------------------------------------
        // UniTask 기반 비동기 메서드 테스트
        // ----------------------------------------------------

        [UnityTest]
        public IEnumerator Tap_WithAsyncActionT_WhenResultIsSuccess_ExecutesAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 성공 결과 생성
            var result = Result<int, string>.Success(100);
            bool asyncActionExecuted = false;

            // Act: 비동기 Action<T>를 사용하여 Tap 호출
            var tappedResult = await result.Tap(async value =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield(); // 간단한 비동기 대기
            });

            // Assert
            Assert.IsTrue(asyncActionExecuted, "Result가 성공일 때 비동기 Action<T>가 실행되어야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });

        [UnityTest]
        public IEnumerator Tap_WithAsyncActionT_WhenResultIsFailure_DoesNotExecuteAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 실패 결과 생성
            var result = Result<int, string>.Failure("error");
            bool asyncActionExecuted = false;

            // Act: 비동기 Action<T>를 사용하여 Tap 호출
            var tappedResult = await result.Tap(async value =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield();
            });

            // Assert
            Assert.IsFalse(asyncActionExecuted, "Result가 실패일 때 비동기 Action<T>는 실행되지 않아야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });

        [UnityTest]
        public IEnumerator Tap_WithAsyncAction_WhenResultIsSuccess_ExecutesAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 성공 결과 생성
            var result = Result<int, string>.Success(200);
            bool asyncActionExecuted = false;

            // Act: 파라미터 없는 비동기 Action을 사용하여 Tap 호출
            var tappedResult = await result.Tap(async () =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield();
            });

            // Assert
            Assert.IsTrue(asyncActionExecuted, "Result가 성공일 때 파라미터 없는 비동기 Action이 실행되어야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });

        [UnityTest]
        public IEnumerator Tap_WithAsyncAction_WhenResultIsFailure_DoesNotExecuteAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 실패 결과 생성
            var result = Result<int, string>.Failure("error");
            bool asyncActionExecuted = false;

            // Act: 파라미터 없는 비동기 Action을 사용하여 Tap 호출
            var tappedResult = await result.Tap(async () =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield();
            });

            // Assert
            Assert.IsFalse(asyncActionExecuted, "Result가 실패일 때 파라미터 없는 비동기 Action은 실행되지 않아야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });

        // UniTask<Result<T, E>>를 대상으로 한 확장 메서드 테스트
        [UnityTest]
        public IEnumerator Tap_WithAsyncActionT_OnUniTaskResult_WhenResultIsSuccess_ExecutesAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 성공 결과 생성
            var result = Result<int, string>.Success(300);
            bool asyncActionExecuted = false;
            var asyncResult = UniTask.FromResult(result);

            // Act
            var tappedResult = await asyncResult.Tap(async value =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield();
            });

            // Assert
            Assert.IsTrue(asyncActionExecuted, "UniTask<Result>가 성공일 때 비동기 Action<T>가 실행되어야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });

        [UnityTest]
        public IEnumerator Tap_WithAsyncActionT_OnUniTaskResult_WhenResultIsFailure_DoesNotExecuteAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 실패 결과 생성
            var result = Result<int, string>.Failure("error");
            bool asyncActionExecuted = false;
            var asyncResult = UniTask.FromResult(result);

            // Act
            var tappedResult = await asyncResult.Tap(async value =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield();
            });

            // Assert
            Assert.IsFalse(asyncActionExecuted, "UniTask<Result>가 실패일 때 비동기 Action<T>는 실행되지 않아야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });

        [UnityTest]
        public IEnumerator Tap_WithAsyncAction_OnUniTaskResult_WhenResultIsSuccess_ExecutesAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 성공 결과 생성
            var result = Result<int, string>.Success(400);
            bool asyncActionExecuted = false;
            var asyncResult = UniTask.FromResult(result);

            // Act
            var tappedResult = await asyncResult.Tap(async () =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield();
            });

            // Assert
            Assert.IsTrue(asyncActionExecuted, "UniTask<Result>가 성공일 때 파라미터 없는 비동기 Action이 실행되어야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });

        [UnityTest]
        public IEnumerator Tap_WithAsyncAction_OnUniTaskResult_WhenResultIsFailure_DoesNotExecuteAsyncAction() => UniTask.ToCoroutine(async () =>
        {
            // Arrange: 실패 결과 생성
            var result = Result<int, string>.Failure("error");
            bool asyncActionExecuted = false;
            var asyncResult = UniTask.FromResult(result);

            // Act
            var tappedResult = await asyncResult.Tap(async () =>
            {
                asyncActionExecuted = true;
                await UniTask.Yield();
            });

            // Assert
            Assert.IsFalse(asyncActionExecuted, "UniTask<Result>가 실패일 때 파라미터 없는 비동기 Action은 실행되지 않아야 합니다.");
            Assert.AreEqual(result, tappedResult, "Tap 메서드는 원래의 Result를 그대로 반환해야 합니다.");
        });
#endif

    }
}
