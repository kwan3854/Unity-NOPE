using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Derived operations (test-architecture.md, section 6): each one is a fixed combination of Bind and the factories,
    /// or returns its receiver.
    /// </summary>
    public sealed class DerivedOperationLawTests
    {
        /// <summary>The handler of MapSafe and BindSafe. With selectors that do not throw it must make no difference.</summary>
        private static readonly Func<Exception, string> Handle = e => "handled: " + e.Message;

        [Test]
        public void Derived_ResultMap_IsBindWithSuccess()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntFunc, (r, f) =>
                Expect.Equal(r.Map(f.Invoke), r.Bind(x => Result<int, string>.Success(f.Invoke(x)))))
                .AssertInputs(0x6BC6CDA1583BB818UL);
        }

        [Test]
        public void Derived_MaybeMap_IsBindWithFrom()
        {
            Property.Check(LawInputs.MaybeInt, Gens.IntFunc, (m, f) =>
                Expect.Equal(m.Map(f.Invoke), m.Bind(x => Maybe<int>.From(f.Invoke(x)))))
                .AssertInputs(0xD3FA33BBF7EBFCDDUL);
        }

        /// <summary>Ensure(p, e) == Bind(x => p(x) ? Success(x) : Failure(e)).</summary>
        [Test]
        public void Derived_ResultEnsure_IsBindWithAPredicate()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntPredicate, Gens.Str, (r, p, e) =>
                Expect.Equal(
                    r.Ensure(p.Invoke, e),
                    r.Bind(x => p.Invoke(x) ? Result<int, string>.Success(x) : Result<int, string>.Failure(e))))
                .AssertInputs(0x299F9BA9B7201833UL);
        }

        /// <summary>Where(p) == Bind(x => p(x) ? From(x) : None).</summary>
        [Test]
        public void Derived_MaybeWhere_IsBindWithAPredicate()
        {
            Property.Check(LawInputs.MaybeInt, Gens.IntPredicate, (m, p) =>
                Expect.Equal(m.Where(p.Invoke), m.Bind(x => p.Invoke(x) ? Maybe<int>.From(x) : Maybe<int>.None)))
                .AssertInputs(0x9E7F36C61D7394EBUL);
        }

        /// <summary>Tap(a) == r, and a ran once, on the value, exactly when r is a success.</summary>
        [Test]
        public void Derived_ResultTap_ReturnsTheReceiver_AndRunsTheActionOnceOnASuccess()
        {
            var seen = new List<int>();
            Property.Check(LawInputs.ResultIntStr, r =>
            {
                seen.Clear();
                Expect.Equal(r.Tap(x => seen.Add(x)), r);
                Expect.Equal(seen.Count, r.IsSuccess ? 1 : 0, "calls of the action");
                if (r.IsSuccess)
                    Expect.Equal(seen[0], r.Value, "argument of the action");
            }).AssertInputs(0x3ED7A1F4C5BADAD7UL);
        }

        /// <summary>Tap(a) == r, and a ran once exactly when r is a success.</summary>
        [Test]
        public void Derived_ResultTapWithoutArgument_ReturnsTheReceiver_AndRunsTheActionOnceOnASuccess()
        {
            var calls = 0;
            Property.Check(LawInputs.ResultIntStr, r =>
            {
                calls = 0;
                Expect.Equal(r.Tap(() => calls++), r);
                Expect.Equal(calls, r.IsSuccess ? 1 : 0, "calls of the action");
            }).AssertInputs(0x3ED7A1F4C5BADAD7UL);
        }

        /// <summary>TapError(a) == r, and a ran once, on the error, exactly when r is a failure (#91).</summary>
        [Test]
        public void Derived_ResultTapError_ReturnsTheReceiver_AndRunsTheActionOnceOnAFailure()
        {
            var seen = new List<string>();
            Property.Check(LawInputs.ResultIntStr, r =>
            {
                seen.Clear();
                Expect.Equal(r.TapError(e => seen.Add(e)), r);
                Expect.Equal(seen.Count, r.IsFailure ? 1 : 0, "calls of the action");
                if (r.IsFailure)
                    Expect.Equal(seen[0], r.Error, "argument of the action");
            }).AssertInputs(0x3ED7A1F4C5BADAD7UL);
        }

        /// <summary>Check(f) == Bind(x => f(x).Map(_ => x)): Bind that keeps the value (#91).</summary>
        [Test]
        public void Derived_ResultCheck_IsBindThatKeepsTheValue()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntBinder, (r, f) =>
                Expect.Equal(r.Check(f.Invoke), r.Bind(x => f.Invoke(x).Map(_ => x))))
                .AssertInputs(0x6207396FF71EF11CUL);
        }

        /// <summary>EnsureWith(p, g) == Bind(x => p(x) ? Success(x) : Failure(g(x))) (#91).</summary>
        [Test]
        public void Derived_ResultEnsureWith_IsBindWithAPredicateAndAnErrorFactory()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntPredicate, Gens.IntFunc, (r, p, g) =>
                Expect.Equal(
                    r.EnsureWith(p.Invoke, x => "e" + g.Invoke(x)),
                    r.Bind(x => p.Invoke(x) ? Result<int, string>.Success(x) : Result<int, string>.Failure("e" + g.Invoke(x)))))
                .AssertInputs(0xE03EE203D82C3456UL);
        }

        /// <summary>GetValueOrDefault(d) == Match(x => x, _ => d) (#91).</summary>
        [Test]
        public void Derived_ResultGetValueOrDefault_IsMatchWithTheArgumentOnAFailure()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, (r, d) =>
                Expect.Equal(r.GetValueOrDefault(d), r.Match(x => x, _ => d)))
                .AssertInputs(0x357477C4CA494554UL);
        }

        /// <summary>Tap(a) == m, and a ran once, on the value, exactly when m has one.</summary>
        [Test]
        public void Derived_MaybeTap_ReturnsTheReceiver_AndRunsTheActionOnceOnAValue()
        {
            var seen = new List<string>();
            Property.Check(LawInputs.MaybeStr, m =>
            {
                seen.Clear();
                Expect.Equal(m.Tap(x => seen.Add(x)), m);
                Expect.Equal(seen.Count, m.HasValue ? 1 : 0, "calls of the action");
                if (m.HasValue)
                    Expect.Equal(seen[0], m.Value, "argument of the action");
            }).AssertInputs(0x2CF6097891E3A0A0UL);
        }

        /// <summary>MapSafe(f, h) == Map(f) when f does not throw (Gens.IntFunc never does).</summary>
        [Test]
        public void Derived_ResultMapSafe_IsMap_WhenTheSelectorDoesNotThrow()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntFunc, (r, f) =>
                Expect.Equal(r.MapSafe(f.Invoke, Handle), r.Map(f.Invoke)))
                .AssertInputs(0x6BC6CDA1583BB818UL);
        }

        /// <summary>BindSafe(f, h) == Bind(f) when f does not throw (Gens.IntBinder never does).</summary>
        [Test]
        public void Derived_ResultBindSafe_IsBind_WhenTheBinderDoesNotThrow()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntBinder, (r, f) =>
                Expect.Equal(r.BindSafe(f.Invoke, Handle), r.Bind(f.Invoke)))
                .AssertInputs(0x6207396FF71EF11CUL);
        }

        /// <summary>Match(Success, Failure) == r.</summary>
        [Test]
        public void Derived_ResultMatch_WithSuccessAndFailure_IsTheReceiver()
        {
            Property.Check(LawInputs.ResultIntStr, r =>
                Expect.Equal(r.Match(x => Result<int, string>.Success(x), e => Result<int, string>.Failure(e)), r))
                .AssertInputs(0x3ED7A1F4C5BADAD7UL);
        }

        /// <summary>Match(From, () => None) == m.</summary>
        [Test]
        public void Derived_MaybeMatch_WithFromAndNone_IsTheReceiver()
        {
            Property.Check(LawInputs.MaybeInt, m =>
                Expect.Equal(m.Match(x => Maybe<int>.From(x), () => Maybe<int>.None), m))
                .AssertInputs(0xBFE59D058EA2C352UL);
        }

        /// <summary>Result.Finally(f) == f(r): a terminal projection (behavior-contract.md, section 4).</summary>
        [Test]
        public void Derived_ResultFinally_IsTheFunctionOfTheReceiver()
        {
            Property.Check(LawInputs.ResultIntStr, LawInputs.ResultFold, (r, f) =>
                Expect.Equal(r.Finally(f.Invoke), f.Invoke(r)))
                .AssertInputs(0x860473437C0E00D1UL);
        }

        /// <summary>
        /// Maybe.Finally(a) == m, and a ran once on m: unlike Result.Finally, it runs an action and returns its receiver
        /// (section 6).
        /// </summary>
        [Test]
        public void Derived_MaybeFinally_ReturnsTheReceiver_AndRunsTheActionOnceOnIt()
        {
            var seen = new List<Maybe<int>>();
            Property.Check(LawInputs.MaybeInt, m =>
            {
                seen.Clear();
                Expect.Equal(m.Finally(x => seen.Add(x)), m);
                Expect.Equal(seen.Count, 1, "calls of the action");
                Expect.Equal(seen[0], m, "argument of the action");
            }).AssertInputs(0xBFE59D058EA2C352UL);
        }
    }
}
