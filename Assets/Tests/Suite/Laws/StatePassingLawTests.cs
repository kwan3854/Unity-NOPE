using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// The state-passing overloads (#81): Op(state, f) is Op(x => f(x, state)), the overload without a state with the
    /// state captured. The same receiver, the same results, and the callbacks run as often, with the same arguments.
    /// The state is a drawn int and every function depends on it, so an overload that passes default(TState) or
    /// another argument in its place breaks a law. Rules S1 to S4 for these overloads are in
    /// Suite/Result/ResultStatePassingTests.cs and Suite/Maybe/MaybeStatePassingTests.cs.
    /// </summary>
    public sealed class StatePassingLawTests
    {
        private static Result<int, string> Binder(int x, int s, NamedFunc<int, int, int> f)
        {
            var y = f.Invoke(x, s);
            return y % 3 == 0 ? Result<int, string>.Failure("b" + y) : Result<int, string>.Success(y);
        }

        private static Maybe<int> MaybeBinder(int x, int s, NamedFunc<int, int, int> f)
        {
            var y = f.Invoke(x, s);
            return y % 3 == 0 ? Maybe<int>.None : Maybe<int>.From(y);
        }

        private static Result<int, string> Fallback(int s, NamedFunc<int, int, int> f)
        {
            var y = f.Invoke(s, s);
            return y % 2 == 0 ? Result<int, string>.Success(y) : Result<int, string>.Failure("o" + y);
        }

        private static int Fold(Result<int, string> r, int s, NamedFunc<int, int, int> f) =>
            r.IsSuccess ? f.Invoke(r.Value, s) : -f.Invoke(r.Error.Length, s);

        /// <summary>Map(s, f) == Map(x => f(x, s)).</summary>
        [Test]
        public void State_ResultMap_IsMapWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(r.Map(s, f.Invoke), r.Map(x => f.Invoke(x, s))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>Bind(s, f) == Bind(x => f(x, s)).</summary>
        [Test]
        public void State_ResultBind_IsBindWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(r.Bind(s, (x, st) => Binder(x, st, f)), r.Bind(x => Binder(x, s, f))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>Tap(s, a) == Tap(x => a(x, s)): the same receiver, and the action ran as often with the same argument.</summary>
        [Test]
        public void State_ResultTap_IsTapWithTheStateCaptured()
        {
            var withState = new List<int>();
            var captured = new List<int>();
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
            {
                withState.Clear();
                captured.Clear();
                Expect.Equal(r.Tap(s, (x, st) => withState.Add(f.Invoke(x, st))), r.Tap(x => captured.Add(f.Invoke(x, s))));
                Expect.Equal(withState, captured, "what the action saw");
            }).AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>Ensure(s, p, e) == Ensure(x => p(x, s), e).</summary>
        [Test]
        public void State_ResultEnsure_IsEnsureWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(
                    r.Ensure(s, (x, st) => f.Invoke(x, st) % 2 == 0, "ensure"),
                    r.Ensure(x => f.Invoke(x, s) % 2 == 0, "ensure")))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>Match(s, f, g) == Match(x => f(x, s), e => g(e, s)).</summary>
        [Test]
        public void State_ResultMatch_IsMatchWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(
                    r.Match(s, (x, st) => f.Invoke(x, st), (e, st) => -f.Invoke(e.Length, st)),
                    r.Match(x => f.Invoke(x, s), e => -f.Invoke(e.Length, s))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>MapError(s, f) == MapError(e => f(e, s)).</summary>
        [Test]
        public void State_ResultMapError_IsMapErrorWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(
                    r.MapError(s, (e, st) => f.Invoke(e.Length, st)),
                    r.MapError(e => f.Invoke(e.Length, s))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>OrElse(s, f) == OrElse(() => f(s)).</summary>
        [Test]
        public void State_ResultOrElse_IsOrElseWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(r.OrElse(s, st => Fallback(st, f)), r.OrElse(() => Fallback(s, f))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>Finally(s, f) == Finally(r => f(r, s)).</summary>
        [Test]
        public void State_ResultFinally_IsFinallyWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(r.Finally(s, (res, st) => Fold(res, st, f)), r.Finally(res => Fold(res, s, f))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>TapError(s, a) == TapError(e => a(e, s)): the same receiver, and the action ran as often with the same argument.</summary>
        [Test]
        public void State_ResultTapError_IsTapErrorWithTheStateCaptured()
        {
            var withState = new List<int>();
            var captured = new List<int>();
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
            {
                withState.Clear();
                captured.Clear();
                Expect.Equal(
                    r.TapError(s, (e, st) => withState.Add(f.Invoke(e.Length, st))),
                    r.TapError(e => captured.Add(f.Invoke(e.Length, s))));
                Expect.Equal(withState, captured, "what the action saw");
            }).AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>Check(s, f) == Check(x => f(x, s)).</summary>
        [Test]
        public void State_ResultCheck_IsCheckWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(r.Check(s, (x, st) => Binder(x, st, f)), r.Check(x => Binder(x, s, f))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>EnsureWith(s, p, g) == EnsureWith(x => p(x, s), x => g(x, s)).</summary>
        [Test]
        public void State_ResultEnsureWith_IsEnsureWithWithTheStateCaptured()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.Int, Gens.IntFunc2, (r, s, f) =>
                Expect.Equal(
                    r.EnsureWith(s, (x, st) => f.Invoke(x, st) % 2 == 0, (x, st) => "w" + f.Invoke(st, x)),
                    r.EnsureWith(x => f.Invoke(x, s) % 2 == 0, x => "w" + f.Invoke(s, x))))
                .AssertInputs(0x4910E9B4C05E52FCUL);
        }

        /// <summary>Maybe: Map(s, f) == Map(x => f(x, s)).</summary>
        [Test]
        public void State_MaybeMap_IsMapWithTheStateCaptured()
        {
            Property.Check(LawInputs.MaybeInt, Gens.Int, Gens.IntFunc2, (m, s, f) =>
                Expect.Equal(m.Map(s, f.Invoke), m.Map(x => f.Invoke(x, s))))
                .AssertInputs(0xC39918F9CC0BEF7BUL);
        }

        /// <summary>Maybe: Bind(s, f) == Bind(x => f(x, s)).</summary>
        [Test]
        public void State_MaybeBind_IsBindWithTheStateCaptured()
        {
            Property.Check(LawInputs.MaybeInt, Gens.Int, Gens.IntFunc2, (m, s, f) =>
                Expect.Equal(m.Bind(s, (x, st) => MaybeBinder(x, st, f)), m.Bind(x => MaybeBinder(x, s, f))))
                .AssertInputs(0xC39918F9CC0BEF7BUL);
        }

        /// <summary>Maybe: Tap(s, a) == Tap(x => a(x, s)): the same receiver, and the action ran as often with the same argument.</summary>
        [Test]
        public void State_MaybeTap_IsTapWithTheStateCaptured()
        {
            var withState = new List<int>();
            var captured = new List<int>();
            Property.Check(LawInputs.MaybeInt, Gens.Int, Gens.IntFunc2, (m, s, f) =>
            {
                withState.Clear();
                captured.Clear();
                Expect.Equal(m.Tap(s, (x, st) => withState.Add(f.Invoke(x, st))), m.Tap(x => captured.Add(f.Invoke(x, s))));
                Expect.Equal(withState, captured, "what the action saw");
            }).AssertInputs(0xC39918F9CC0BEF7BUL);
        }

        /// <summary>Maybe: Where(s, p) == Where(x => p(x, s)).</summary>
        [Test]
        public void State_MaybeWhere_IsWhereWithTheStateCaptured()
        {
            Property.Check(LawInputs.MaybeInt, Gens.Int, Gens.IntFunc2, (m, s, f) =>
                Expect.Equal(m.Where(s, (x, st) => f.Invoke(x, st) % 2 == 0), m.Where(x => f.Invoke(x, s) % 2 == 0)))
                .AssertInputs(0xC39918F9CC0BEF7BUL);
        }

        /// <summary>Maybe: Match(s, f, g) == Match(x => f(x, s), () => g(s)).</summary>
        [Test]
        public void State_MaybeMatch_IsMatchWithTheStateCaptured()
        {
            Property.Check(LawInputs.MaybeInt, Gens.Int, Gens.IntFunc2, (m, s, f) =>
                Expect.Equal(
                    m.Match(s, (x, st) => f.Invoke(x, st), st => -f.Invoke(st, st)),
                    m.Match(x => f.Invoke(x, s), () => -f.Invoke(s, s))))
                .AssertInputs(0xC39918F9CC0BEF7BUL);
        }

        /// <summary>Maybe: ToResultWith(s, g) == ToResult(g(s)) for a factory without side effects.</summary>
        [Test]
        public void State_MaybeToResultWith_IsToResultWithTheFactorysError()
        {
            Property.Check(LawInputs.MaybeInt, Gens.Int, Gens.IntFunc2, (m, s, f) =>
                Expect.Equal(m.ToResultWith(s, st => "n" + f.Invoke(st, st)), m.ToResult("n" + f.Invoke(s, s))))
                .AssertInputs(0xC39918F9CC0BEF7BUL);
        }
    }
}
