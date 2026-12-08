using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Maybe.Or (docs/testing/behavior-contract.md, sections 3, 6 and 8).
    /// </summary>
    public sealed class OrTests
    {
        [Test]
        public void Or_Maybe_WithValue_ReturnsReceiver()
        {
            Expect.Equal(Maybe<int>.From(10).Or(Maybe<int>.From(20)), Maybe<int>.From(10));
            Expect.Equal(Maybe<int>.From(10).Or(Maybe<int>.None), Maybe<int>.From(10));
        }

        [Test]
        public void Or_Maybe_WithNone_ReturnsFallbackMaybe()
        {
            Expect.Equal(Maybe<int>.None.Or(Maybe<int>.From(20)), Maybe<int>.From(20));
            Expect.Equal(Maybe<int>.None.Or(Maybe<int>.None), Maybe<int>.None);
        }

        [Test]
        public void Or_Value_WithValue_ReturnsReceiver()
        {
            Expect.Equal(Maybe<int>.From(30).Or(40), Maybe<int>.From(30));
            Expect.Equal(Maybe<string>.From("keep").Or((string)null), Maybe<string>.From("keep"));
        }

        [Test]
        public void Or_Value_WithNone_ReturnsMaybeFromFallbackValue()
        {
            Expect.Equal(Maybe<int>.None.Or(40), Maybe<int>.From(40));
            Expect.Equal(Maybe<int>.None.Or(0), Maybe<int>.From(0));
            Expect.Equal(Maybe<string>.None.Or("fallback"), Maybe<string>.From("fallback"));
        }

        [Test]
        public void Or_Value_WithNoneAndNullFallback_ProducesNone_X4_Issue62()
        {
            Expect.Equal(Maybe<string>.None.Or((string)null), Maybe<string>.None);
            Expect.Equal(Maybe<int?>.None.Or((int?)null), Maybe<int?>.None);
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void Or_UniTask_CompletedInputs_CompleteSynchronously()
        {
            var maybeValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(222)).Or(Maybe<int>.From(333)));
            Assert.That(maybeValue.CompletedSynchronously, Is.True);
            Expect.Equal(maybeValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(222)));

            var maybeNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Or(Maybe<int>.From(333)));
            Assert.That(maybeNone.CompletedSynchronously, Is.True);
            Expect.Equal(maybeNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(333)));

            var valueWithValue = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(444)).Or(555));
            Assert.That(valueWithValue.CompletedSynchronously, Is.True);
            Expect.Equal(valueWithValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(444)));

            var valueWithNone = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).Or(555));
            Assert.That(valueWithNone.CompletedSynchronously, Is.True);
            Expect.Equal(valueWithNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(555)));
        }

        [Test]
        public void Or_UniTask_PendingInputs_AwaitedAtMostOnce_AndPreferReceiverWhenBothHaveValue()
        {
            var receiverMaybe = new ManualUniTask<Maybe<int>>();
            var probeMaybe = UniTaskProbe.Observe(() => receiverMaybe.Task.Or(Maybe<int>.From(333)));
            Assert.That(probeMaybe.IsPending, Is.True);
            receiverMaybe.SetResult(Maybe<int>.From(222));
            Expect.Equal(probeMaybe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(222)));
            Assert.That(receiverMaybe.AwaitCount, Is.EqualTo(1));

            var receiverMaybeNone = new ManualUniTask<Maybe<int>>();
            var probeMaybeNone = UniTaskProbe.Observe(() => receiverMaybeNone.Task.Or(Maybe<int>.From(333)));
            Assert.That(probeMaybeNone.IsPending, Is.True);
            receiverMaybeNone.SetResult(Maybe<int>.None);
            Expect.Equal(probeMaybeNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(333)));
            Assert.That(receiverMaybeNone.AwaitCount, Is.EqualTo(1));

            var receiverValue = new ManualUniTask<Maybe<int>>();
            var probeValue = UniTaskProbe.Observe(() => receiverValue.Task.Or(555));
            Assert.That(probeValue.IsPending, Is.True);
            receiverValue.SetResult(Maybe<int>.None);
            Expect.Equal(probeValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(555)));
            Assert.That(receiverValue.AwaitCount, Is.EqualTo(1));
        }

        [Test]
        public void Or_Value_UniTask_WithNoneAndNullFallback_ProducesNone_X4_Issue62()
        {
            // Declared deviation X4 (#62): Maybe.Or(T) wraps fallbackValue in Maybe.From, turning null into None.
            var completedNullRef = UniTaskProbe.Observe(() => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.None).Or((string)null));
            Assert.That(completedNullRef.CompletedSynchronously, Is.True);
            Expect.Equal(completedNullRef.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var pendingNullNullable = new ManualUniTask<Maybe<int?>>();
            var pendingProbe = UniTaskProbe.Observe(() => pendingNullNullable.Task.Or((int?)null));
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNullNullable.SetResult(Maybe<int?>.None);
            Expect.Equal(pendingProbe.Outcome, Outcome<Maybe<int?>>.OfValue(Maybe<int?>.None));
            Assert.That(pendingNullNullable.AwaitCount, Is.EqualTo(1));

            var keepProbe = UniTaskProbe.Observe(() => ManualUniTask<Maybe<string>>.Completed(Maybe<string>.From("keep")).Or((string)null));
            Expect.Equal(keepProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("keep")));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void Or_Awaitable_CompletedInputs_CompleteSynchronously()
        {
            var maybeValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(222)).Or(Maybe<int>.From(333)));
            Assert.That(maybeValue.CompletedSynchronously, Is.True);
            Expect.Equal(maybeValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(222)));

            var maybeNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Or(Maybe<int>.From(333)));
            Assert.That(maybeNone.CompletedSynchronously, Is.True);
            Expect.Equal(maybeNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(333)));

            var valueWithValue = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(444)).Or(555));
            Assert.That(valueWithValue.CompletedSynchronously, Is.True);
            Expect.Equal(valueWithValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(444)));

            var valueWithNone = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).Or(555));
            Assert.That(valueWithNone.CompletedSynchronously, Is.True);
            Expect.Equal(valueWithNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(555)));
        }

        [Test]
        public void Or_Awaitable_PendingInputs_AwaitedAtMostOnce_AndPreferReceiverWhenBothHaveValue()
        {
            var receiverMaybe = new ManualAwaitable<Maybe<int>>();
            var probeMaybe = AwaitableProbe.Observe(() => receiverMaybe.Task.Or(Maybe<int>.From(333)));
            Assert.That(probeMaybe.IsPending, Is.True);
            receiverMaybe.SetResult(Maybe<int>.From(222));
            Expect.Equal(probeMaybe.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(222)));

            var receiverMaybeNone = new ManualAwaitable<Maybe<int>>();
            var probeMaybeNone = AwaitableProbe.Observe(() => receiverMaybeNone.Task.Or(Maybe<int>.From(333)));
            Assert.That(probeMaybeNone.IsPending, Is.True);
            receiverMaybeNone.SetResult(Maybe<int>.None);
            Expect.Equal(probeMaybeNone.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(333)));

            var receiverValue = new ManualAwaitable<Maybe<int>>();
            var probeValue = AwaitableProbe.Observe(() => receiverValue.Task.Or(555));
            Assert.That(probeValue.IsPending, Is.True);
            receiverValue.SetResult(Maybe<int>.None);
            Expect.Equal(probeValue.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(555)));
        }

        [Test]
        public void Or_Value_Awaitable_WithNoneAndNullFallback_ProducesNone_X4_Issue62()
        {
            // Declared deviation X4 (#62): Maybe.Or(T) wraps fallbackValue in Maybe.From, turning null into None.
            var completedNullRef = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.None).Or((string)null));
            Assert.That(completedNullRef.CompletedSynchronously, Is.True);
            Expect.Equal(completedNullRef.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.None));

            var pendingNullNullable = new ManualAwaitable<Maybe<int?>>();
            var pendingProbe = AwaitableProbe.Observe(() => pendingNullNullable.Task.Or((int?)null));
            Assert.That(pendingProbe.IsPending, Is.True);
            pendingNullNullable.SetResult(Maybe<int?>.None);
            Expect.Equal(pendingProbe.Outcome, Outcome<Maybe<int?>>.OfValue(Maybe<int?>.None));

            var keepProbe = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<string>>.Completed(Maybe<string>.From("keep")).Or((string)null));
            Expect.Equal(keepProbe.Outcome, Outcome<Maybe<string>>.OfValue(Maybe<string>.From("keep")));
        }
#endif
    }
}
