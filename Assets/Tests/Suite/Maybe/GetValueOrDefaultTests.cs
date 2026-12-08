using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.GetValueOrDefault (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class GetValueOrDefaultTests
    {
        [Test]
        public void GetValueOrDefault_WithValue_ReturnsContainedValue()
        {
            Assert.That(Maybe<int>.From(42).GetValueOrDefault(), Is.EqualTo(42));
            Assert.That(Maybe<string>.From("Hello").GetValueOrDefault("Default"), Is.EqualTo("Hello"));
            Assert.That(Maybe<int>.From(0).GetValueOrDefault(99), Is.EqualTo(0));
        }

        [Test]
        public void GetValueOrDefault_WithNone_WithoutArgument_ReturnsTypeDefault()
        {
            Assert.That(Maybe<int>.None.GetValueOrDefault(), Is.EqualTo(default(int)));
            Assert.That(Maybe<string>.None.GetValueOrDefault(), Is.Null);
        }

        [Test]
        public void GetValueOrDefault_WithNone_WithArgument_ReturnsProvidedDefault()
        {
            Assert.That(Maybe<string>.None.GetValueOrDefault("Fallback"), Is.EqualTo("Fallback"));
            Assert.That(Maybe<int>.None.GetValueOrDefault(99), Is.EqualTo(99));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void GetValueOrDefault_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var withValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("AsyncHello")).GetValueOrDefault("AsyncDefault"));
            Assert.That(withValue.CompletedSynchronously, Is.True);
            Expect.Equal(withValue.Outcome, Outcome<string>.OfValue("AsyncHello"));

            var withNoneDefault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.None).GetValueOrDefault("FallbackAsync"));
            Assert.That(withNoneDefault.CompletedSynchronously, Is.True);
            Expect.Equal(withNoneDefault.Outcome, Outcome<string>.OfValue("FallbackAsync"));

            var withNoneOmitted = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).GetValueOrDefault());
            Assert.That(withNoneOmitted.CompletedSynchronously, Is.True);
            Expect.Equal(withNoneOmitted.Outcome, Outcome<int>.OfValue(0));
        }

        [Test]
        public void GetValueOrDefault_UniTask_PendingInputs_AwaitedAtMostOnce()
        {
            var valueSource = new ManualUniTask<Maybe<int>>();
            var valueProbe = UniTaskProbe.Observe(() => valueSource.Task.GetValueOrDefault(99));
            Assert.That(valueProbe.IsPending, Is.True);
            valueSource.SetResult(Maybe<int>.From(0));
            Expect.Equal(valueProbe.Outcome, Outcome<int>.OfValue(0));
            Assert.That(valueSource.AwaitCount, Is.EqualTo(1));

            var noneSource = new ManualUniTask<Maybe<string>>();
            var noneProbe = UniTaskProbe.Observe(() => noneSource.Task.GetValueOrDefault("FallbackAsync"));
            Assert.That(noneProbe.IsPending, Is.True);
            noneSource.SetResult(Maybe<string>.None);
            Expect.Equal(noneProbe.Outcome, Outcome<string>.OfValue("FallbackAsync"));
            Assert.That(noneSource.AwaitCount, Is.EqualTo(1));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void GetValueOrDefault_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var withValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("AsyncHello")).GetValueOrDefault("AsyncDefault"));
            Assert.That(withValue.CompletedSynchronously, Is.True);
            Expect.Equal(withValue.Outcome, Outcome<string>.OfValue("AsyncHello"));

            var withNoneDefault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.None).GetValueOrDefault("FallbackAsync"));
            Assert.That(withNoneDefault.CompletedSynchronously, Is.True);
            Expect.Equal(withNoneDefault.Outcome, Outcome<string>.OfValue("FallbackAsync"));

            var withNoneOmitted = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).GetValueOrDefault());
            Assert.That(withNoneOmitted.CompletedSynchronously, Is.True);
            Expect.Equal(withNoneOmitted.Outcome, Outcome<int>.OfValue(0));
        }

        [Test]
        public void GetValueOrDefault_Awaitable_PendingInputs_AwaitedAtMostOnce()
        {
            var valueSource = new ManualAwaitable<Maybe<int>>();
            var valueProbe = AwaitableProbe.Observe(() => valueSource.Task.GetValueOrDefault(99));
            Assert.That(valueProbe.IsPending, Is.True);
            valueSource.SetResult(Maybe<int>.From(0));
            Expect.Equal(valueProbe.Outcome, Outcome<int>.OfValue(0));

            var noneSource = new ManualAwaitable<Maybe<string>>();
            var noneProbe = AwaitableProbe.Observe(() => noneSource.Task.GetValueOrDefault("FallbackAsync"));
            Assert.That(noneProbe.IsPending, Is.True);
            noneSource.SetResult(Maybe<string>.None);
            Expect.Equal(noneProbe.Outcome, Outcome<string>.OfValue("FallbackAsync"));
        }
#endif
    }
}
