using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.GetValueOrThrow (docs/testing/behavior-contract.md, sections 3 and 6).
    /// </summary>
    public sealed class GetValueOrThrowTests
    {
        private const string ExpectedDefaultMessage = "No value present in Maybe.";

        [Test]
        public void GetValueOrThrow_WithValue_ReturnsContainedValue()
        {
            Assert.That(Maybe<int>.From(123).GetValueOrThrow(), Is.EqualTo(123));
            Assert.That(Maybe<int>.From(0).GetValueOrThrow(), Is.EqualTo(0));
            Assert.That(Maybe<int>.From(123).GetValueOrThrow(new ArgumentException("unused")), Is.EqualTo(123));
        }

        [Test]
        public void GetValueOrThrow_WithNone_WithoutCustomException_ThrowsInvalidOperationWithContractMessage()
        {
            var omitted = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow());
            var explicitNull = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow(null));

            Assert.That(omitted.Message, Is.EqualTo(ExpectedDefaultMessage));
            Assert.That(explicitNull.Message, Is.EqualTo(ExpectedDefaultMessage));
        }

        [Test]
        public void GetValueOrThrow_WithNone_WithCustomException_ThrowsSameInstance()
        {
            var customArgument = new ArgumentException("Custom error");
            var thrownArgument = Assert.Throws<ArgumentException>(() => Maybe<int>.None.GetValueOrThrow(customArgument));
            Assert.That(thrownArgument, Is.SameAs(customArgument));

            var customInvalidOp = new InvalidOperationException("Different message");
            var thrownInvalidOp = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow(customInvalidOp));
            Assert.That(thrownInvalidOp, Is.SameAs(customInvalidOp));
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void GetValueOrThrow_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var ok = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(111)).GetValueOrThrow());
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<int>.OfValue(111));

            var custom = new ArgumentException("custom sync");
            var faultedCustom = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).GetValueOrThrow(custom));
            Assert.That(faultedCustom.CompletedSynchronously, Is.True);
            Expect.Equal(faultedCustom.Outcome, Outcome<int>.Faulted(custom));

            var faultedDefault = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).GetValueOrThrow());
            Assert.That(faultedDefault.CompletedSynchronously, Is.True);
            Assert.That(faultedDefault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(faultedDefault.Outcome.Exception, Is.TypeOf<InvalidOperationException>());
            Assert.That(faultedDefault.Outcome.Exception.Message, Is.EqualTo(ExpectedDefaultMessage));
        }

        [Test]
        public void GetValueOrThrow_UniTask_WithNone_WithCustomException_ReturnsFaultedTaskWithSameInstance()
        {
            var custom = new ArgumentException("Custom async error");
            var pendingSource = new ManualUniTask<Maybe<int>>();

            var probe = UniTaskProbe.Observe(() => pendingSource.Task.GetValueOrThrow(custom));
            Assert.That(probe.IsPending, Is.True);

            pendingSource.SetResult(Maybe<int>.None);
            Expect.Equal(probe.Outcome, Outcome<int>.Faulted(custom));
            Assert.That(probe.Outcome.Exception, Is.SameAs(custom));
            Assert.That(pendingSource.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void GetValueOrThrow_UniTask_WithNone_WithoutCustomException_ReturnsFaultedTaskWithContractMessage()
        {
            var omittedSource = new ManualUniTask<Maybe<int>>();
            var omittedProbe = UniTaskProbe.Observe(() => omittedSource.Task.GetValueOrThrow());
            Assert.That(omittedProbe.IsPending, Is.True);
            omittedSource.SetResult(Maybe<int>.None);
            Assert.That(omittedProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(omittedProbe.Outcome.Exception, Is.TypeOf<InvalidOperationException>());
            Assert.That(omittedProbe.Outcome.Exception.Message, Is.EqualTo(ExpectedDefaultMessage));
            Assert.That(omittedSource.AwaitCount, Is.EqualTo(1));

            var explicitNullSource = new ManualUniTask<Maybe<int>>();
            var explicitNullProbe = UniTaskProbe.Observe(() => explicitNullSource.Task.GetValueOrThrow(null));
            Assert.That(explicitNullProbe.IsPending, Is.True);
            explicitNullSource.SetResult(Maybe<int>.None);
            Assert.That(explicitNullProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(explicitNullProbe.Outcome.Exception, Is.TypeOf<InvalidOperationException>());
            Assert.That(explicitNullProbe.Outcome.Exception.Message, Is.EqualTo(ExpectedDefaultMessage));
            Assert.That(explicitNullSource.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void GetValueOrThrow_UniTask_PendingValue_AwaitedAtMostOnce()
        {
            var source = new ManualUniTask<Maybe<int>>();
            var probe = UniTaskProbe.Observe(() => source.Task.GetValueOrThrow(new ArgumentException("unused")));
            Assert.That(probe.IsPending, Is.True);

            source.SetResult(Maybe<int>.From(0));
            Expect.Equal(probe.Outcome, Outcome<int>.OfValue(0));
            Assert.That(source.AwaitCount, Is.EqualTo(1));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void GetValueOrThrow_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var ok = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(111)).GetValueOrThrow());
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<int>.OfValue(111));

            var custom = new ArgumentException("custom sync");
            var faultedCustom = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).GetValueOrThrow(custom));
            Assert.That(faultedCustom.CompletedSynchronously, Is.True);
            Expect.Equal(faultedCustom.Outcome, Outcome<int>.Faulted(custom));

            var faultedDefault = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).GetValueOrThrow());
            Assert.That(faultedDefault.CompletedSynchronously, Is.True);
            Assert.That(faultedDefault.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(faultedDefault.Outcome.Exception, Is.TypeOf<InvalidOperationException>());
            Assert.That(faultedDefault.Outcome.Exception.Message, Is.EqualTo(ExpectedDefaultMessage));
        }

        [Test]
        public void GetValueOrThrow_Awaitable_WithNone_WithCustomException_ReturnsFaultedTaskWithSameInstance()
        {
            var custom = new ArgumentException("Custom async error");
            var pendingSource = new ManualAwaitable<Maybe<int>>();

            var probe = AwaitableProbe.Observe(() => pendingSource.Task.GetValueOrThrow(custom));
            Assert.That(probe.IsPending, Is.True);

            pendingSource.SetResult(Maybe<int>.None);
            Expect.Equal(probe.Outcome, Outcome<int>.Faulted(custom));
            Assert.That(probe.Outcome.Exception, Is.SameAs(custom));
        }

        [Test]
        public void GetValueOrThrow_Awaitable_WithNone_WithoutCustomException_ReturnsFaultedTaskWithContractMessage()
        {
            var omittedSource = new ManualAwaitable<Maybe<int>>();
            var omittedProbe = AwaitableProbe.Observe(() => omittedSource.Task.GetValueOrThrow());
            Assert.That(omittedProbe.IsPending, Is.True);
            omittedSource.SetResult(Maybe<int>.None);
            Assert.That(omittedProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(omittedProbe.Outcome.Exception, Is.TypeOf<InvalidOperationException>());
            Assert.That(omittedProbe.Outcome.Exception.Message, Is.EqualTo(ExpectedDefaultMessage));

            var explicitNullSource = new ManualAwaitable<Maybe<int>>();
            var explicitNullProbe = AwaitableProbe.Observe(() => explicitNullSource.Task.GetValueOrThrow(null));
            Assert.That(explicitNullProbe.IsPending, Is.True);
            explicitNullSource.SetResult(Maybe<int>.None);
            Assert.That(explicitNullProbe.Outcome.Kind, Is.EqualTo(OutcomeKind.Faulted));
            Assert.That(explicitNullProbe.Outcome.Exception, Is.TypeOf<InvalidOperationException>());
            Assert.That(explicitNullProbe.Outcome.Exception.Message, Is.EqualTo(ExpectedDefaultMessage));
        }

        [Test]
        public void GetValueOrThrow_Awaitable_PendingValue_AwaitedAtMostOnce()
        {
            var source = new ManualAwaitable<Maybe<int>>();
            var probe = AwaitableProbe.Observe(() => source.Task.GetValueOrThrow(new ArgumentException("unused")));
            Assert.That(probe.IsPending, Is.True);

            source.SetResult(Maybe<int>.From(0));
            Expect.Equal(probe.Outcome, Outcome<int>.OfValue(0));
        }
#endif
    }
}
