#if NOPE_UNITASK
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Maybe;
using NUnit.Framework;

namespace NOPE.Tests.Regression
{
    /// <summary>
    /// #51: when the awaited collection is null, the asynchronous Maybe collection overloads fault with an
    /// ArgumentNullException whose ParamName is the method's own parameter (asyncSource / asyncDict), not the
    /// name of a local variable (source / dict).
    /// Each test drives the source through a UniTaskCompletionSource: completed before the call, or pending at
    /// the call and completed afterwards. Every faulted task is observed.
    /// </summary>
    public class Issue51_AsyncCollectionParamNameTests
    {
        private static UniTask<TSource> Source<TSource>(bool pending, out UniTaskCompletionSource<TSource> completion)
            where TSource : class
        {
            completion = new UniTaskCompletionSource<TSource>();
            if (!pending)
                completion.TrySetResult(null);
            return completion.Task;
        }

        private static void AssertFaultsWithParamName<TSource, TResult>(
            bool pending,
            Func<UniTask<TSource>, UniTask<TResult>> call,
            string expectedParamName)
            where TSource : class
        {
            var task = call(Source<TSource>(pending, out var completion));

            if (pending)
            {
                Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Pending), "must wait for the source");
                completion.TrySetResult(null);
            }

            Assert.That(task.Status, Is.EqualTo(UniTaskStatus.Faulted));
            var ex = Assert.Throws<ArgumentNullException>(() => task.GetAwaiter().GetResult());
            Assert.That(ex.ParamName, Is.EqualTo(expectedParamName));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryFirst_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<int>, Maybe<int>>(pending, s => s.TryFirst(), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryFirst_Predicate_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<int>, Maybe<int>>(pending, s => s.TryFirst(x => true), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryFirst_AsyncPredicate_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<int>, Maybe<int>>(
                pending, s => s.TryFirst(x => UniTask.FromResult(true)), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryLast_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<int>, Maybe<int>>(pending, s => s.TryLast(), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryLast_Predicate_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<int>, Maybe<int>>(pending, s => s.TryLast(x => true), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryLast_AsyncPredicate_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<int>, Maybe<int>>(
                pending, s => s.TryLast(x => UniTask.FromResult(true)), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Choose_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<Maybe<int>>, IEnumerable<int>>(pending, s => s.Choose(), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Choose_Selector_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<Maybe<int>>, IEnumerable<int>>(
                pending, s => s.Choose(x => x + 1), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Choose_AsyncSelector_NullAwaitedSource_ParamNameIsAsyncSource(bool pending)
        {
            AssertFaultsWithParamName<IEnumerable<Maybe<int>>, IEnumerable<int>>(
                pending, s => s.Choose(x => UniTask.FromResult(x + 1)), "asyncSource");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TryFind_NullAwaitedDictionary_ParamNameIsAsyncDict(bool pending)
        {
            AssertFaultsWithParamName<IDictionary<string, int>, Maybe<int>>(pending, d => d.TryFind("key"), "asyncDict");
        }
    }
}
#endif
