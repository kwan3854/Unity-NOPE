using System;
using System.Collections.Generic;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Contract
{
    /// <summary>
    /// Probes that pin the synchronous behaviors docs/testing/behavior-contract.md calls out. Each
    /// assertion is a sentence of the contract. The explicit exceptions X1 to X7 are in
    /// <see cref="ExplicitExceptionTests"/>, the asynchronous probes in UniTaskContractProbeTests and its
    /// Awaitable twin.
    /// </summary>
    public sealed class ContractProbeTests
    {
        private static readonly Func<Exception, string> TypeName = e => e.GetType().Name;

        // Typed delegates: a bare `x => throw ...` lambda is ambiguous between the synchronous and the
        // task-returning overloads of MapSafe / TapSafe / Result.Of (CS0121).
        private static Func<int, int> Throwing(Exception e) => x => throw e;
        private static Func<int> ThrowingFunc(Exception e) => () => throw e;
        private static Action<int> ThrowingAction(Exception e) => x => throw e;

        // ---- types -------------------------------------------------------------------------

        [Test]
        public void Result_Default_IsAFailureWithTheDefaultError()
        {
            Result<int, string> d = default;
            Assert.That(d.IsFailure, Is.True);
            Assert.That(d.Error, Is.Null);
            Assert.That(d == Result<int, string>.Failure(null), Is.True);
            Assert.That(d.GetHashCode(), Is.EqualTo(0));
        }

        [Test]
        public void Accessors_ThrowWithTheseMessages()
        {
            var v = Assert.Throws<InvalidOperationException>(() => { var _ = Result<int, string>.Failure("e").Value; });
            var e = Assert.Throws<InvalidOperationException>(() => { var _ = Result<int, string>.Success(1).Error; });
            var m = Assert.Throws<InvalidOperationException>(() => { var _ = Maybe<int>.None.Value; });
            var g = Assert.Throws<InvalidOperationException>(() => Maybe<int>.None.GetValueOrThrow());
            Assert.That(v.Message, Is.EqualTo("Attempted to access Value of a failed Result. Error: e"), "names the error (#90)");
            Assert.That(e.Message, Is.EqualTo("Attempted to access Error of a successful Result."));
            Assert.That(m.Message, Is.EqualTo("No value in Maybe."));
            Assert.That(g.Message, Is.EqualTo("No value present in Maybe."));
        }

        [Test]
        public void Result_NullPayloads_AreAllowed_AndHashToZero()
        {
            var s = Result<string, string>.Success(null);
            var f = Result<string, string>.Failure(null);
            Assert.That(s.IsSuccess, Is.True);
            Assert.That(s.Value, Is.Null);
            Assert.That(f.Error, Is.Null);
            Assert.That(s.GetHashCode(), Is.EqualTo(0));
            Assert.That(f.GetHashCode(), Is.EqualTo(0));
            Assert.That(s == f, Is.False, "same hash, not equal");
            Assert.That(Result<int, int>.Success(5).GetHashCode(), Is.EqualTo(5.GetHashCode()));
            Assert.That(Result<int, int>.Success(5) == Result<int, int>.Failure(5), Is.False);
        }

        [Test]
        public void Maybe_FromNull_IsNone_AndDefaultIsNone()
        {
            Assert.That(Maybe<string>.From(null).HasNoValue, Is.True);
            Assert.That(default(Maybe<int>).HasNoValue, Is.True);
            Assert.That(Maybe<int?>.From(null).HasNoValue, Is.True);
            Maybe<string> viaOperator = (string)null;
            Assert.That(viaOperator.HasNoValue, Is.True);
            Assert.That(Maybe<int>.None.GetHashCode(), Is.EqualTo(0));
            Assert.That(Maybe<int>.From(0) == Maybe<int>.None, Is.False);
            Assert.That(Maybe<int>.From(0).GetHashCode(), Is.EqualTo(0), "From(0) and None collide, but are not equal");
        }

        [Test]
        public void Unit_IsEquatable_AndEveryUnitIsEqual()
        {
            Assert.That(typeof(IEquatable<Unit>).IsAssignableFrom(typeof(Unit)), Is.True, "IEquatable<Unit> (#102)");
            Assert.That(default(Unit).Equals(Unit.Value), Is.True, "Equals(object)");
            Assert.That(Unit.Value == default, Is.True, "==");
            Assert.That(Unit.Value.Equals(default), Is.False, "the literal default is a null object: no public Equals(Unit)");
            Assert.That(Unit.Value.GetHashCode(), Is.EqualTo(0), "GetHashCode");
            Assert.That(Result<Unit, string>.Success(Unit.Value) == Result<Unit, string>.Success(default), Is.True);
        }

        // ---- null callbacks ----------------------------------------------------------------

        [Test]
        public void NullCallback_ThrowsNullReference_OnlyWhenItWouldBeInvoked()
        {
            Func<int, int> selector = null;
            Assert.Throws<NullReferenceException>(() => Result<int, string>.Success(1).Map(selector));
            Expect.Equal(Result<int, string>.Failure("e").Map(selector), Result<int, string>.Failure("e"), "Result.Map on a failure");
            Func<int, Maybe<int>> binder = null;
            Assert.Throws<NullReferenceException>(() => Maybe<int>.From(1).Bind(binder));
            Expect.Equal(Maybe<int>.None.Bind(binder), Maybe<int>.None, "Maybe.Bind on None");
        }

        [Test]
        public void SafeFamily_NullCallback_BecomesAFailure_ThroughTheHandler()
        {
            Func<int, int> selector = null;
            Action<int> action = null;
            Func<int> func = null;
            Expect.Equal(Result<int, string>.Success(1).MapSafe(selector, TypeName), Result<int, string>.Failure("NullReferenceException"));
            Expect.Equal(Result<int, string>.Success(1).TapSafe(action, TypeName), Result<int, string>.Failure("NullReferenceException"));
            Expect.Equal(Result.Of(func, TypeName), Result<int, string>.Failure("NullReferenceException"));
        }

        [Test]
        public void SafeFamily_NullHandler_ThrowsOnlyWhenAnExceptionIsHandled()
        {
            Func<Exception, string> handler = null;
            Expect.Equal(Result<int, string>.Success(1).MapSafe(x => x + 1, handler), Result<int, string>.Success(2));
            Assert.Throws<NullReferenceException>(() => Result<int, string>.Success(1).MapSafe(Throwing(new InvalidOperationException()), handler));
        }

        [Test]
        public void SafeFamily_AHandlerThatThrows_Propagates()
        {
            var boom = new InvalidOperationException("handler");
            var a = Assert.Throws<InvalidOperationException>(() =>
                Result<int, string>.Success(1).MapSafe(Throwing(new ArgumentException()), new Func<Exception, string>(e => throw boom)));
            var b = Assert.Throws<InvalidOperationException>(() =>
                Result<int, string>.Success(1).TapSafe(ThrowingAction(new ArgumentException()), new Func<Exception, string>(e => throw boom)));
            var c = Assert.Throws<InvalidOperationException>(() =>
                Result.Of(ThrowingFunc(new ArgumentException()), new Func<Exception, string>(e => throw boom)));
            Assert.That(a, Is.SameAs(boom));
            Assert.That(b, Is.SameAs(boom));
            Assert.That(c, Is.SameAs(boom));
        }

        [Test]
        public void SafeFamily_TheHandlerReceivesTheThrownInstance()
        {
            var boom = new InvalidOperationException("x");
            Exception seen = null;
            var mapped = Result<int, string>.Success(1).MapSafe(Throwing(boom), e =>
            {
                seen = e;
                return "h";
            });
            Assert.That(seen, Is.SameAs(boom));
            Expect.Equal(mapped, Result<int, string>.Failure("h"));
        }

        // ---- Maybe -------------------------------------------------------------------------

        [Test]
        public void Maybe_GetValueOrThrow_ThrowsTheGivenInstance()
        {
            var custom = new ArgumentException("mine");
            var thrown = Assert.Throws<ArgumentException>(() => Maybe<int>.None.GetValueOrThrow(custom));
            Assert.That(thrown, Is.SameAs(custom));
            Assert.That(Maybe<int>.From(3).GetValueOrThrow(custom), Is.EqualTo(3));
        }

#if UNITY_5_3_OR_NEWER
        [Test]
        [Category("UnityOnly")]
        public void Maybe_FromADestroyedUnityObject_HasAValue_TheGenericNullCheckIsAReferenceCheck()
        {
            var go = new UnityEngine.GameObject("nope-probe");
            UnityEngine.Object.DestroyImmediate(go);
            Assert.That(go == null, Is.True, "Unity's overloaded == reports the destroyed object as null");
            Assert.That(Maybe<UnityEngine.GameObject>.From(go).HasValue, Is.True);
        }
#endif

        // ---- collections -------------------------------------------------------------------

        [Test]
        public void TryFirst_TryLast_TryFind_CheckTheirArgumentsAtTheCall()
        {
            IEnumerable<int> nullSource = null;
            Func<int, bool> nullPredicate = null;
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryFirst()).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new[] { 1 }.TryFirst(nullPredicate)).ParamName, Is.EqualTo("predicate"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullSource.TryLast()).ParamName, Is.EqualTo("source"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new[] { 1 }.TryLast(nullPredicate)).ParamName, Is.EqualTo("predicate"));
            IDictionary<int, int> nullDict = null;
            Assert.That(Assert.Throws<ArgumentNullException>(() => nullDict.TryFind(1)).ParamName, Is.EqualTo("dict"));
        }

        // ---- Combine -----------------------------------------------------------------------

        [Test]
        public void Combine_FirstFailureInArgumentOrder_EmptyIsSuccess_NullArrayThrows()
        {
            var ok = Result<int, string>.Success(1);
            var f1 = Result<int, string>.Failure("e1");
            var f2 = Result<string, string>.Failure("e2");
            Expect.Equal(Result.Combine(ok, f2), Result<Unit, string>.Failure("e2"));
            Expect.Equal(Result.Combine(f1, f2), Result<Unit, string>.Failure("e1"));
            Expect.Equal(Result.CombineValues(f1, f2), Result<(int, string), string>.Failure("e1"));
            Expect.Equal(Result.CombineValues(ok, Result<string, string>.Success("s")), Result<(int, string), string>.Success((1, "s")));

            Assert.That(Result.Combine(new Result<Unit, string>[0]).IsSuccess, Is.True);
            var empty = Result.CombineValues(new Result<int, string>[0]);
            Assert.That(empty.IsSuccess, Is.True);
            Assert.That(empty.Value, Is.Empty);

            // Two to five arguments of one type bind to the fixed-arity (tuple) overload, not to params.
            Expect.Equal(
                Result.CombineValues(ok, Result<int, string>.Success(2), Result<int, string>.Success(3)),
                Result<(int, int, int), string>.Success((1, 2, 3)));
            CollectionAssert.AreEqual(new[] { 1, 2 }, Result.CombineValues(new[] { ok, Result<int, string>.Success(2) }).Value);
            Expect.Equal(Result.CombineValues(new[] { ok, Result<int, string>.Failure("x"), Result<int, string>.Failure("y") }).Error, "x");

            Result<int, string>[] nullArray = null;
            Assert.Throws<NullReferenceException>(() => Result.CombineValues(nullArray));
            Result<Unit, string>[] nullUnits = null;
            Assert.Throws<NullReferenceException>(() => Result.Combine(nullUnits));
        }
    }
}
