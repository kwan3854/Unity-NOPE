using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// Unity object liveness helpers: Maybe&lt;T&gt;.FromAlive, MaybeExtensions.WhereAlive and
    /// MaybeExtensions.TryGetAlive (docs/testing/behavior-contract.md, sections 2, 3 and 6).
    /// </summary>
    public sealed class AliveTests
    {
        private static readonly Maybe<int>[] AsyncValues =
        {
            Maybe<int>.From(42),
            Maybe<int>.From(0),
            Maybe<int>.None,
        };

        // ---- Pure .NET & cross-runtime synchronous behavior ----------------------------------------

        [Test]
        public void FromAlive_NonNullValue_HasValueAndPreservesIdentity()
        {
            var fromInt = Maybe<int>.FromAlive(42);
            Assert.That(fromInt.HasValue, Is.True);
            Assert.That(fromInt.HasNoValue, Is.False);
            Assert.That(fromInt.Value, Is.EqualTo(42));

            var fromZero = Maybe<int>.FromAlive(0);
            Assert.That(fromZero.HasValue, Is.True);
            Assert.That(fromZero.Value, Is.EqualTo(0));

            var fromString = Maybe<string>.FromAlive("alive");
            Assert.That(fromString.HasValue, Is.True);
            Assert.That(fromString.Value, Is.EqualTo("alive"));

            var fromNullable = Maybe<int?>.FromAlive(7);
            Assert.That(fromNullable.HasValue, Is.True);
            Assert.That(fromNullable.Value, Is.EqualTo(7));

            var plainStruct = new PlainStruct(19);
            var fromNullablePlain = Maybe<PlainStruct?>.FromAlive(plainStruct);
            Assert.That(fromNullablePlain.HasValue, Is.True);
            Assert.That(fromNullablePlain.Value, Is.EqualTo(plainStruct));

            var sneakyStruct = new SneakyStruct(23);
            Assert.That(sneakyStruct.Equals(null), Is.True, "precondition: struct Equals(null) returns true");
            var fromNullableSneaky = Maybe<SneakyStruct?>.FromAlive(sneakyStruct);
            Assert.That(fromNullableSneaky.HasValue, Is.True);
            Assert.That(fromNullableSneaky.Value.HasValue, Is.True);
            Assert.That(fromNullableSneaky.Value.Value.Number, Is.EqualTo(23));

            // Pins the IsNullableValueType guard in front of value.Equals(null): a non-nullable struct
            // whose Equals(null) returns true must never be treated as null/None.
            var fromNonNullableSneaky = Maybe<SneakyStruct>.FromAlive(sneakyStruct);
            Assert.That(fromNonNullableSneaky.HasValue, Is.True);
            Assert.That(fromNonNullableSneaky.Value.Number, Is.EqualTo(23));

            var item = new ReferenceItem(11);
            var fromRef = Maybe<ReferenceItem>.FromAlive(item);
            Assert.That(fromRef.HasValue, Is.True);
            Assert.That(fromRef.Value, Is.SameAs(item));

            // Non-Unity type that claims to equal null must NOT be treated as destroyed.
            var fakeNull = new FakeNullItem();
            Assert.That(fakeNull.Equals(null), Is.True, "precondition: user Equals(null) returns true");
            Assert.That(fakeNull == null, Is.True, "precondition: user == null returns true");

            var fromFakeConcrete = Maybe<FakeNullItem>.FromAlive(fakeNull);
            Assert.That(fromFakeConcrete.HasValue, Is.True);
            Assert.That(fromFakeConcrete.Value, Is.SameAs(fakeNull));

            var fromFakeInterface = Maybe<IPlainTarget>.FromAlive(fakeNull);
            Assert.That(fromFakeInterface.HasValue, Is.True);
            Assert.That(fromFakeInterface.Value, Is.SameAs(fakeNull));

            var fromFakeObject = Maybe<object>.FromAlive(fakeNull);
            Assert.That(fromFakeObject.HasValue, Is.True);
            Assert.That(fromFakeObject.Value, Is.SameAs(fakeNull));
        }

        [Test]
        public void FromAlive_Null_ReturnsNone()
        {
            var fromNullString = Maybe<string>.FromAlive(null);
            Assert.That(fromNullString.HasValue, Is.False);
            Assert.That(fromNullString.HasNoValue, Is.True);
            Expect.Equal(fromNullString, Maybe<string>.None);
            Assert.That(fromNullString.GetHashCode(), Is.EqualTo(0));

            var fromNullObject = Maybe<object>.FromAlive(null);
            Assert.That(fromNullObject.HasValue, Is.False);
            Expect.Equal(fromNullObject, Maybe<object>.None);

            var fromNullInterface = Maybe<IPlainTarget>.FromAlive(null);
            Assert.That(fromNullInterface.HasValue, Is.False);
            Expect.Equal(fromNullInterface, Maybe<IPlainTarget>.None);

            var fromNullNullable = Maybe<int?>.FromAlive(null);
            Assert.That(fromNullNullable.HasValue, Is.False);
            Expect.Equal(fromNullNullable, Maybe<int?>.None);

            var fromNullPlainStruct = Maybe<PlainStruct?>.FromAlive(null);
            Assert.That(fromNullPlainStruct.HasValue, Is.False);
            Expect.Equal(fromNullPlainStruct, Maybe<PlainStruct?>.None);

            var fromNullSneakyStruct = Maybe<SneakyStruct?>.FromAlive(null);
            Assert.That(fromNullSneakyStruct.HasValue, Is.False);
            Expect.Equal(fromNullSneakyStruct, Maybe<SneakyStruct?>.None);
        }

        [Test]
        public void WhereAlive_Sync_LiveValueReturnsSameMaybe_AndNoneReturnsNone()
        {
            Expect.Equal(Maybe<int>.From(42).WhereAlive(), Maybe<int>.From(42));
            Expect.Equal(Maybe<int>.From(0).WhereAlive(), Maybe<int>.From(0));
            Expect.Equal(Maybe<int>.None.WhereAlive(), Maybe<int>.None);
            Expect.Equal(default(Maybe<int>).WhereAlive(), Maybe<int>.None);
            Expect.Equal(Maybe<string>.From("hello").WhereAlive(), Maybe<string>.From("hello"));
            Expect.Equal(Maybe<string>.None.WhereAlive(), Maybe<string>.None);
            Expect.Equal(Maybe<int?>.From(5).WhereAlive(), Maybe<int?>.From(5));
            Expect.Equal(Maybe<int?>.From(null).WhereAlive(), Maybe<int?>.None);

            var item = new ReferenceItem(3);
            var kept = Maybe<ReferenceItem>.From(item).WhereAlive();
            Assert.That(kept.HasValue, Is.True);
            Assert.That(kept.Value, Is.SameAs(item));

            // User Equals(null) override must not fool WhereAlive.
            var fakeNull = new FakeNullItem();
            Assert.That(Maybe<FakeNullItem>.From(fakeNull).WhereAlive().Value, Is.SameAs(fakeNull));
            Assert.That(Maybe<IPlainTarget>.From(fakeNull).WhereAlive().Value, Is.SameAs(fakeNull));
            Assert.That(Maybe<object>.From(fakeNull).WhereAlive().Value, Is.SameAs(fakeNull));
        }

        [Test]
        public void TryGetAlive_Sync_WithLiveValue_ReturnsTrueAndOutputsValue()
        {
            Assert.That(Maybe<int>.From(42).TryGetAlive(out var intVal), Is.True);
            Assert.That(intVal, Is.EqualTo(42));

            Assert.That(Maybe<int>.From(0).TryGetAlive(out var zeroVal), Is.True);
            Assert.That(zeroVal, Is.EqualTo(0));

            Assert.That(Maybe<int?>.From(9).TryGetAlive(out var nullableVal), Is.True);
            Assert.That(nullableVal, Is.EqualTo(9));

            var item = new ReferenceItem(5);
            Assert.That(Maybe<ReferenceItem>.From(item).TryGetAlive(out var refVal), Is.True);
            Assert.That(refVal, Is.SameAs(item));

            // User Equals(null) override must not fool TryGetAlive.
            var fakeNull = new FakeNullItem();
            Assert.That(Maybe<FakeNullItem>.From(fakeNull).TryGetAlive(out var fakeConcrete), Is.True);
            Assert.That(fakeConcrete, Is.SameAs(fakeNull));
            Assert.That(Maybe<IPlainTarget>.From(fakeNull).TryGetAlive(out var fakeIface), Is.True);
            Assert.That(fakeIface, Is.SameAs(fakeNull));
            Assert.That(Maybe<object>.From(fakeNull).TryGetAlive(out var fakeObj), Is.True);
            Assert.That(fakeObj, Is.SameAs(fakeNull));
        }

        [Test]
        public void TryGetAlive_Sync_WithNone_ReturnsFalseAndResetsOutToDefault()
        {
            var intVal = 99;
            Assert.That(Maybe<int>.None.TryGetAlive(out intVal), Is.False);
            Assert.That(intVal, Is.EqualTo(default(int)));

            var objVal = new object();
            Assert.That(Maybe<object>.From(null).TryGetAlive(out objVal), Is.False);
            Assert.That(objVal, Is.Null);

            var refVal = new ReferenceItem(1);
            Assert.That(Maybe<ReferenceItem>.None.TryGetAlive(out refVal), Is.False);
            Assert.That(refVal, Is.Null);

            int? nullableVal = 12;
            Assert.That(Maybe<int?>.From(null).TryGetAlive(out nullableVal), Is.False);
            Assert.That(nullableVal, Is.Null);
        }

#if NOPE_UNITASK
        // ---- UniTask -------------------------------------------------------------------------------

        [Test]
        public void WhereAlive_UniTask_SyncEqualsAsync_ForEveryInputState()
        {
            UniTaskEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.WhereAlive", AsyncValues,
                m => m.WhereAlive(),
                t => t.WhereAlive());
        }

        [Test]
        public void WhereAlive_UniTask_CompletedInputs_CompleteSynchronously_AndPendingAwaitedOnce()
        {
            var ok = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.From(42)).WhereAlive());
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var none = UniTaskProbe.Observe(() => ManualUniTask<Maybe<int>>.Completed(Maybe<int>.None).WhereAlive());
            Assert.That(none.CompletedSynchronously, Is.True);
            Expect.Equal(none.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var item = new ReferenceItem(7);
            var source = new ManualUniTask<Maybe<ReferenceItem>>();
            var probe = UniTaskProbe.Observe(() => source.Task.WhereAlive());
            Assert.That(probe.IsPending, Is.True);
            source.SetResult(Maybe<ReferenceItem>.From(item));
            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(probe.Outcome.Value.HasValue, Is.True);
            Assert.That(probe.Outcome.Value.Value, Is.SameAs(item));
            Assert.That(source.AwaitCount, Is.EqualTo(1));

            // Cancellation propagates as Canceled (never converted to None).
            var token = CancelTokens.Create("WhereAlive_UniTask");
            var cancelSource = new ManualUniTask<Maybe<int>>();
            var cancelProbe = UniTaskProbe.Observe(() => cancelSource.Task.WhereAlive());
            Assert.That(cancelProbe.IsPending, Is.True);
            cancelSource.SetCanceled(token);
            Expect.Equal(cancelProbe.Outcome, Outcome<Maybe<int>>.Canceled(new OperationCanceledException(token)));
            Assert.That(cancelSource.AwaitCount, Is.EqualTo(1));
        }
#endif

#if NOPE_AWAITABLE
        // ---- Awaitable -----------------------------------------------------------------------------

        [Test]
        public void WhereAlive_Awaitable_SyncEqualsAsync_ForEveryInputState()
        {
            AwaitableEquivalence.Inputs<Maybe<int>, Maybe<int>>(
                "Maybe.WhereAlive", AsyncValues,
                m => m.WhereAlive(),
                t => t.WhereAlive());
        }

        [Test]
        public void WhereAlive_Awaitable_CompletedInputs_CompleteSynchronously_AndPendingAwaitedOnce()
        {
            var ok = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.From(42)).WhereAlive());
            Assert.That(ok.CompletedSynchronously, Is.True);
            Expect.Equal(ok.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.From(42)));

            var none = AwaitableProbe.Observe(() => ManualAwaitable<Maybe<int>>.Completed(Maybe<int>.None).WhereAlive());
            Assert.That(none.CompletedSynchronously, Is.True);
            Expect.Equal(none.Outcome, Outcome<Maybe<int>>.OfValue(Maybe<int>.None));

            var item = new ReferenceItem(7);
            var source = new ManualAwaitable<Maybe<ReferenceItem>>();
            var probe = AwaitableProbe.Observe(() => source.Task.WhereAlive());
            Assert.That(probe.IsPending, Is.True);
            source.SetResult(Maybe<ReferenceItem>.From(item));
            Assert.That(probe.Outcome.Kind, Is.EqualTo(OutcomeKind.Value));
            Assert.That(probe.Outcome.Value.HasValue, Is.True);
            Assert.That(probe.Outcome.Value.Value, Is.SameAs(item));

            // Cancellation propagates as Canceled (never converted to None).
            var token = CancelTokens.Create("WhereAlive_Awaitable");
            var cancelSource = new ManualAwaitable<Maybe<int>>();
            var cancelProbe = AwaitableProbe.Observe(() => cancelSource.Task.WhereAlive());
            Assert.That(cancelProbe.IsPending, Is.True);
            cancelSource.SetCanceled(token);
            Expect.Equal(cancelProbe.Outcome, Outcome<Maybe<int>>.Canceled(new OperationCanceledException(token)));
        }
#endif

#if UNITY_5_3_OR_NEWER
        // ---- Unity real DestroyImmediate tests (PlayMode Mono & IL2CPP) ----------------------------

        [Test]
        [Category("UnityOnly")]
        public void FromAlive_UnityObject_TreatsDestroyedAsNone_AndExistingFromIsUnchanged()
        {
            var go = new UnityEngine.GameObject("nope-alive-from");
            try
            {
                var alive = Maybe<UnityEngine.GameObject>.FromAlive(go);
                Assert.That(alive.HasValue, Is.True);
                Assert.That(alive.Value, Is.SameAs(go));
                Expect.Equal(alive, Maybe<UnityEngine.GameObject>.From(go));

                UnityEngine.Object.DestroyImmediate(go);
                Assert.That(go == null, Is.True, "precondition: Unity reports destroyed object as null");

                var dead = Maybe<UnityEngine.GameObject>.FromAlive(go);
                Assert.That(dead.HasValue, Is.False);
                Assert.That(dead.HasNoValue, Is.True);
                Assert.That(dead == Maybe<UnityEngine.GameObject>.None, Is.True);
                Assert.That(dead.Equals(Maybe<UnityEngine.GameObject>.None), Is.True);
                Assert.That(dead.GetHashCode(), Is.EqualTo(0));

                // Existing Maybe<T>.From and Maybe<T> equality must not change.
                var legacy = Maybe<UnityEngine.GameObject>.From(go);
                Assert.That(legacy.HasValue, Is.True);
                Assert.That(legacy.Value, Is.SameAs(go));
                Assert.That(legacy == Maybe<UnityEngine.GameObject>.None, Is.False);
                Assert.That(legacy == dead, Is.False);
            }
            finally
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void WhereAlive_AndTryGetAlive_UnityObject_ChecksAtUseWithoutCaching_AndEqualityFollowsHelper()
        {
            var go = new UnityEngine.GameObject("nope-alive-use-time");
            try
            {
                var maybe = Maybe<UnityEngine.GameObject>.From(go);

                // Alive before destruction.
                Assert.That(maybe.WhereAlive().HasValue, Is.True);
                Assert.That(maybe.WhereAlive().Value, Is.SameAs(go));
                Assert.That(maybe.TryGetAlive(out var aliveOut), Is.True);
                Assert.That(aliveOut, Is.SameAs(go));

                UnityEngine.Object.DestroyImmediate(go);

                // Re-checked on the same Maybe instance: no caching.
                var filtered = maybe.WhereAlive();
                Assert.That(filtered.HasValue, Is.False);
                Assert.That(filtered == Maybe<UnityEngine.GameObject>.None, Is.True);
                Assert.That(filtered.GetHashCode(), Is.EqualTo(0));

                // Out parameter is reset to null (not left holding the destroyed reference).
                var outVal = go;
                Assert.That(maybe.TryGetAlive(out outVal), Is.False);
                Assert.That(ReferenceEquals(outVal, null), Is.True);

                // Existing Maybe<T> equality is unchanged on the original value.
                Assert.That(maybe.HasValue, Is.True);
                Assert.That(maybe == Maybe<UnityEngine.GameObject>.None, Is.False);
                Assert.That(maybe == filtered, Is.False);
            }
            finally
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void WhereAlive_AndTryGetAlive_DestroyedComponent_AndDestroyedGameObjectSeenThroughComponent()
        {
            // Case 1: Destroy only the component while its owning GameObject stays alive.
            var host1 = new UnityEngine.GameObject("nope-alive-comp-only");
            var host2 = new UnityEngine.GameObject("nope-alive-go-through-comp");
            try
            {
                var comp1 = host1.AddComponent<MaybeAliveTestBehaviour>();
                var maybeComp1 = Maybe<MaybeAliveTestBehaviour>.From(comp1);
                var maybeHost1 = Maybe<UnityEngine.GameObject>.From(host1);

                Assert.That(maybeComp1.TryGetAlive(out var liveComp1), Is.True);
                Assert.That(liveComp1, Is.SameAs(comp1));

                UnityEngine.Object.DestroyImmediate(comp1);

                Assert.That(Maybe<MaybeAliveTestBehaviour>.FromAlive(comp1).HasValue, Is.False);
                Assert.That(maybeComp1.WhereAlive() == Maybe<MaybeAliveTestBehaviour>.None, Is.True);
                var outComp1 = comp1;
                Assert.That(maybeComp1.TryGetAlive(out outComp1), Is.False);
                Assert.That(ReferenceEquals(outComp1, null), Is.True);

                // Owning GameObject is still alive.
                Assert.That(maybeHost1.WhereAlive().HasValue, Is.True);
                Assert.That(maybeHost1.TryGetAlive(out var stillAliveHost), Is.True);
                Assert.That(stillAliveHost, Is.SameAs(host1));

                // Case 2: Destroy the owning GameObject and observe through its components.
                var comp2 = host2.AddComponent<MaybeAliveTestBehaviour>();
                var transform2 = host2.transform;
                var maybeComp2 = Maybe<MaybeAliveTestBehaviour>.From(comp2);
                var maybeTransform2 = Maybe<UnityEngine.Transform>.From(transform2);

                Assert.That(maybeComp2.WhereAlive().HasValue, Is.True);
                Assert.That(maybeTransform2.WhereAlive().HasValue, Is.True);

                UnityEngine.Object.DestroyImmediate(host2);

                Assert.That(Maybe<MaybeAliveTestBehaviour>.FromAlive(comp2).HasValue, Is.False);
                Assert.That(maybeComp2.WhereAlive() == Maybe<MaybeAliveTestBehaviour>.None, Is.True);
                var outComp2 = comp2;
                Assert.That(maybeComp2.TryGetAlive(out outComp2), Is.False);
                Assert.That(ReferenceEquals(outComp2, null), Is.True);

                Assert.That(Maybe<UnityEngine.Transform>.FromAlive(transform2).HasValue, Is.False);
                Assert.That(maybeTransform2.WhereAlive() == Maybe<UnityEngine.Transform>.None, Is.True);
                var outTransform2 = transform2;
                Assert.That(maybeTransform2.TryGetAlive(out outTransform2), Is.False);
                Assert.That(ReferenceEquals(outTransform2, null), Is.True);
            }
            finally
            {
                if (host1 != null)
                    UnityEngine.Object.DestroyImmediate(host1);
                if (host2 != null)
                    UnityEngine.Object.DestroyImmediate(host2);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void WhereAlive_AndTryGetAlive_InterfaceAndObjectTypedUnityObject_AndUserEqualsOverrideNotFooled()
        {
            var host = new UnityEngine.GameObject("nope-alive-interface");
            try
            {
                var comp = host.AddComponent<MaybeAliveTestBehaviour>();
                var viaInterface = Maybe<IMaybeAliveTestTarget>.From(comp);
                var viaObject = Maybe<object>.From(comp);
                var hostViaObject = Maybe<object>.From(host);

                Assert.That(Maybe<IMaybeAliveTestTarget>.FromAlive(comp).HasValue, Is.True);
                Assert.That(Maybe<object>.FromAlive(comp).HasValue, Is.True);
                Assert.That(Maybe<object>.FromAlive(host).HasValue, Is.True);
                Assert.That(viaInterface.WhereAlive().HasValue, Is.True);
                Assert.That(viaObject.WhereAlive().HasValue, Is.True);
                Assert.That(hostViaObject.WhereAlive().HasValue, Is.True);
                Assert.That(viaInterface.TryGetAlive(out var liveIface), Is.True);
                Assert.That(liveIface, Is.SameAs(comp));
                Assert.That(viaObject.TryGetAlive(out var liveObj), Is.True);
                Assert.That(liveObj, Is.SameAs(comp));
                Assert.That(hostViaObject.TryGetAlive(out var liveHostObj), Is.True);
                Assert.That(liveHostObj, Is.SameAs(host));

                UnityEngine.Object.DestroyImmediate(host);

                // Even though MaybeAliveTestBehaviour overrides Equals(null) => false, Unity's == detects destruction.
                Assert.That(comp.Equals(null), Is.False, "precondition: subclass Equals(null) returns false");

                Assert.That(Maybe<IMaybeAliveTestTarget>.FromAlive(comp) == Maybe<IMaybeAliveTestTarget>.None, Is.True);
                Assert.That(Maybe<object>.FromAlive(comp) == Maybe<object>.None, Is.True);
                Assert.That(Maybe<object>.FromAlive(host) == Maybe<object>.None, Is.True);
                Assert.That(viaInterface.WhereAlive() == Maybe<IMaybeAliveTestTarget>.None, Is.True);
                Assert.That(viaObject.WhereAlive() == Maybe<object>.None, Is.True);
                Assert.That(hostViaObject.WhereAlive() == Maybe<object>.None, Is.True);

                IMaybeAliveTestTarget outIface = comp;
                Assert.That(viaInterface.TryGetAlive(out outIface), Is.False);
                Assert.That(ReferenceEquals(outIface, null), Is.True);

                object outObj = comp;
                Assert.That(viaObject.TryGetAlive(out outObj), Is.False);
                Assert.That(ReferenceEquals(outObj, null), Is.True);

                object outHostObj = host;
                Assert.That(hostViaObject.TryGetAlive(out outHostObj), Is.False);
                Assert.That(ReferenceEquals(outHostObj, null), Is.True);

                // Plain non-Unity object implementing the same interface and overriding Equals(null) => true is still alive.
                var plainFakeNull = new FakeNullUnityInterfaceItem();
                Assert.That(plainFakeNull.Equals(null), Is.True);
                Assert.That(Maybe<IMaybeAliveTestTarget>.FromAlive(plainFakeNull).Value, Is.SameAs(plainFakeNull));
                Assert.That(Maybe<IMaybeAliveTestTarget>.From(plainFakeNull).WhereAlive().Value, Is.SameAs(plainFakeNull));
                Assert.That(Maybe<IMaybeAliveTestTarget>.From(plainFakeNull).TryGetAlive(out var plainOut), Is.True);
                Assert.That(plainOut, Is.SameAs(plainFakeNull));
            }
            finally
            {
                if (host != null)
                    UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        [Category("UnityOnly")]
        public void WhereAlive_AndTryGetAlive_DestroyedScriptableObject()
        {
            var asset = UnityEngine.ScriptableObject.CreateInstance<UnityEngine.ScriptableObject>();
            try
            {
                var maybe = Maybe<UnityEngine.ScriptableObject>.From(asset);
                Assert.That(Maybe<UnityEngine.ScriptableObject>.FromAlive(asset).HasValue, Is.True);
                Assert.That(maybe.WhereAlive().HasValue, Is.True);
                Assert.That(maybe.TryGetAlive(out var liveAsset), Is.True);
                Assert.That(liveAsset, Is.SameAs(asset));

                UnityEngine.Object.DestroyImmediate(asset);

                Assert.That(Maybe<UnityEngine.ScriptableObject>.FromAlive(asset) == Maybe<UnityEngine.ScriptableObject>.None, Is.True);
                Assert.That(maybe.WhereAlive() == Maybe<UnityEngine.ScriptableObject>.None, Is.True);
                var outAsset = asset;
                Assert.That(maybe.TryGetAlive(out outAsset), Is.False);
                Assert.That(ReferenceEquals(outAsset, null), Is.True);
            }
            finally
            {
                if (asset != null)
                    UnityEngine.Object.DestroyImmediate(asset);
            }
        }

#if NOPE_UNITASK
        [Test]
        [Category("UnityOnly")]
        public void WhereAlive_UniTask_DestroyedUnityObjectWhilePending_ReturnsNone()
        {
            var go = new UnityEngine.GameObject("nope-alive-unitask-pending");
            try
            {
                var maybe = Maybe<UnityEngine.GameObject>.From(go);
                var source = new ManualUniTask<Maybe<UnityEngine.GameObject>>();
                var probe = UniTaskProbe.Observe(() => source.Task.WhereAlive());
                Assert.That(probe.IsPending, Is.True);

                UnityEngine.Object.DestroyImmediate(go);
                source.SetResult(maybe);

                Expect.Equal(probe.Outcome, Outcome<Maybe<UnityEngine.GameObject>>.OfValue(Maybe<UnityEngine.GameObject>.None));
                Assert.That(source.AwaitCount, Is.EqualTo(1));
            }
            finally
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }
#endif

#if NOPE_AWAITABLE
        [Test]
        [Category("UnityOnly")]
        public void WhereAlive_Awaitable_DestroyedUnityObjectWhilePending_ReturnsNone()
        {
            var go = new UnityEngine.GameObject("nope-alive-awaitable-pending");
            try
            {
                var maybe = Maybe<UnityEngine.GameObject>.From(go);
                var source = new ManualAwaitable<Maybe<UnityEngine.GameObject>>();
                var probe = AwaitableProbe.Observe(() => source.Task.WhereAlive());
                Assert.That(probe.IsPending, Is.True);

                UnityEngine.Object.DestroyImmediate(go);
                source.SetResult(maybe);

                Expect.Equal(probe.Outcome, Outcome<Maybe<UnityEngine.GameObject>>.OfValue(Maybe<UnityEngine.GameObject>.None));
            }
            finally
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }
        }
#endif

        private sealed class FakeNullUnityInterfaceItem : IMaybeAliveTestTarget
        {
            public int Tag => 1;

            public override bool Equals(object obj) => obj is null || ReferenceEquals(this, obj);

            public override int GetHashCode() => 0;
        }

        private static void Seed168_UntypedAsyncLambdaInUnityOnlyRegion()
        {
            _ = Maybe<int>.From(1).Select(async x => x + 1);
        }
#endif

        private interface IPlainTarget
        {
            int Id { get; }
        }

        private sealed class ReferenceItem
        {
            public ReferenceItem(int id)
            {
                Id = id;
            }

            public int Id { get; }
        }

        private sealed class FakeNullItem : IPlainTarget
        {
            public int Id => 99;

            public override bool Equals(object obj) => obj is null || ReferenceEquals(this, obj);

            public override int GetHashCode() => 0;

            public static bool operator ==(FakeNullItem left, FakeNullItem right) => left is null || right is null || ReferenceEquals(left, right);

            public static bool operator !=(FakeNullItem left, FakeNullItem right) => !(left == right);
        }

        private readonly struct PlainStruct
        {
            public PlainStruct(int value)
            {
                Value = value;
            }

            public int Value { get; }
        }

        private readonly struct SneakyStruct
        {
            public SneakyStruct(int number)
            {
                Number = number;
            }

            public int Number { get; }

            public override bool Equals(object obj) => obj is null || (obj is SneakyStruct other && Number == other.Number);

            public override int GetHashCode() => Number;
        }
    }
}
