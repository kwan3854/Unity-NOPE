using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;
using static NOPE.Tests.Suite.Results.ResultAnchors;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// The state-passing overloads of Result (#81). Each takes a state before its callbacks and passes it to every
    /// callback as the last argument; the rules S1 to S4 (behavior-contract.md, section 3) hold as in the overload
    /// without a state. The state here is a reference, so a trace shows that the callback got that very instance; the
    /// laws that make Op(state, f) equal to Op(x => f(x, state)) are in Suite/Laws/StatePassingLawTests.cs.
    /// </summary>
    public sealed class ResultStatePassingTests
    {
        /// <summary>A state that equals only itself.</summary>
        private sealed class Token
        {
            private readonly string _name;

            public Token(string name) => _name = name;

            public override string ToString() => _name;
        }

        private static readonly Token State = new Token("state");

        private static readonly InvalidOperationException Boom = new InvalidOperationException("boom");

        private static Trace Called(string name, object argument) => TraceOf((name, argument), ("state", State));

        private static void AssertThrowsTheNullReference<T>(Func<T> call)
        {
            var outcome = Run(call);
            Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        private static void AssertThrowsBoom<T>(Func<T> call) => Expect.Equal(Run(call), Outcome<T>.Threw(Boom));

        // ---- Map -----------------------------------------------------------------------------------

        [Test]
        public void MapState_S2_S3_RunsTheSelectorOnceWithTheValueAndTheState_OnlyOnSuccess()
        {
            var trace = new Trace();
            Func<int, Token, string> selector = (x, s) =>
            {
                trace.Add("selector", x);
                trace.Add("state", s);
                return "v" + x;
            };

            Expect.Equal(Ok.Map(State, selector), Result<string, string>.Success("v" + Value));
            Expect.Equal(trace, Called("selector", Value));

            trace = new Trace();
            Expect.Equal(Err.Map(State, selector), Result<string, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran off-path");
        }

        [Test]
        public void MapState_S1_S4_NullThrowsOnlyOnSuccess_AndAnExceptionPassesThrough()
        {
            Func<int, Token, string> nullSelector = null;
            AssertThrowsTheNullReference(() => Ok.Map(State, nullSelector));
            Expect.Equal(Err.Map(State, nullSelector), Result<string, string>.Failure(Error));
            Func<int, Token, string> thrower = (x, s) => throw Boom;
            AssertThrowsBoom(() => Ok.Map(State, thrower));
        }

        // ---- Bind ----------------------------------------------------------------------------------

        [Test]
        public void BindState_S2_S3_RunsTheBinderOnceWithTheValueAndTheState_OnlyOnSuccess()
        {
            var trace = new Trace();
            Func<int, Token, Result<string, string>> binder = (x, s) =>
            {
                trace.Add("binder", x);
                trace.Add("state", s);
                return Result<string, string>.Failure("b" + x);
            };

            Expect.Equal(Ok.Bind(State, binder), Result<string, string>.Failure("b" + Value));
            Expect.Equal(trace, Called("binder", Value));

            trace = new Trace();
            Expect.Equal(Err.Bind(State, binder), Result<string, string>.Failure(Error));
            Assert.That(trace.Count, Is.EqualTo(0), "the binder ran off-path");
        }

        [Test]
        public void BindState_S1_S4_NullThrowsOnlyOnSuccess_AndAnExceptionPassesThrough()
        {
            Func<int, Token, Result<string, string>> nullBinder = null;
            AssertThrowsTheNullReference(() => Ok.Bind(State, nullBinder));
            Expect.Equal(Err.Bind(State, nullBinder), Result<string, string>.Failure(Error));
            Func<int, Token, Result<string, string>> thrower = (x, s) => throw Boom;
            AssertThrowsBoom(() => Ok.Bind(State, thrower));
        }

        // ---- Tap -----------------------------------------------------------------------------------

        [Test]
        public void TapState_S2_S3_RunsTheActionOnceWithTheValueAndTheState_OnlyOnSuccess()
        {
            var trace = new Trace();
            Action<int, Token> action = (x, s) =>
            {
                trace.Add("action", x);
                trace.Add("state", s);
            };

            Expect.Equal(Ok.Tap(State, action), Ok);
            Expect.Equal(trace, Called("action", Value));

            trace = new Trace();
            Expect.Equal(Err.Tap(State, action), Err);
            Assert.That(trace.Count, Is.EqualTo(0), "the action ran off-path");
        }

        [Test]
        public void TapState_S1_S4_NullThrowsOnlyOnSuccess_AndAnExceptionPassesThrough()
        {
            Action<int, Token> nullAction = null;
            AssertThrowsTheNullReference(() => Ok.Tap(State, nullAction));
            Expect.Equal(Err.Tap(State, nullAction), Err);
            // A lambda that only throws would bind the overload reserved for #105 (CS0619): the action is typed.
            Action<int, Token> throwing = (x, s) => throw Boom;
            AssertThrowsBoom(() => Ok.Tap(State, throwing));
        }

        // ---- Ensure --------------------------------------------------------------------------------

        [Test]
        public void EnsureState_S2_S3_RunsThePredicateOnceWithTheValueAndTheState_OnlyOnSuccess()
        {
            var trace = new Trace();
            Func<int, Token, bool> pass = (x, s) =>
            {
                trace.Add("predicate", x);
                trace.Add("state", s);
                return true;
            };
            Func<int, Token, bool> fail = (x, s) =>
            {
                trace.Add("predicate", x);
                trace.Add("state", s);
                return false;
            };

            Expect.Equal(Ok.Ensure(State, pass, "ensure"), Ok);
            Expect.Equal(trace, Called("predicate", Value));

            trace = new Trace();
            Expect.Equal(Ok.Ensure(State, fail, "ensure"), Result<int, string>.Failure("ensure"));
            Expect.Equal(trace, Called("predicate", Value));

            trace = new Trace();
            Expect.Equal(Err.Ensure(State, fail, "ensure"), Err);
            Assert.That(trace.Count, Is.EqualTo(0), "the predicate ran off-path");
        }

        [Test]
        public void EnsureState_S1_S4_NullThrowsOnlyOnSuccess_AndAnExceptionPassesThrough()
        {
            Func<int, Token, bool> nullPredicate = null;
            AssertThrowsTheNullReference(() => Ok.Ensure(State, nullPredicate, "ensure"));
            Expect.Equal(Err.Ensure(State, nullPredicate, "ensure"), Err);
            // A typed delegate: a lambda that only throws fits the asynchronous state overload too (CS0121 since #105, as
            // Ensure(x => throw ..., error) without a state).
            Func<int, Token, bool> thrower = (x, s) => throw Boom;
            AssertThrowsBoom(() => Ok.Ensure(State, thrower, "ensure"));
        }

        // ---- Match ---------------------------------------------------------------------------------

        [Test]
        public void MatchState_S2_RunsExactlyOneCallbackOnceWithItsPayloadAndTheState()
        {
            var trace = new Trace();
            Func<int, Token, string> onSuccess = (x, s) =>
            {
                trace.Add("onSuccess", x);
                trace.Add("state", s);
                return "s" + x;
            };
            Func<string, Token, string> onFailure = (e, s) =>
            {
                trace.Add("onFailure", e);
                trace.Add("state", s);
                return "f" + e;
            };

            Assert.That(Ok.Match(State, onSuccess, onFailure), Is.EqualTo("s" + Value));
            Expect.Equal(trace, Called("onSuccess", Value));

            trace = new Trace();
            Assert.That(Err.Match(State, onSuccess, onFailure), Is.EqualTo("f" + Error));
            Expect.Equal(trace, Called("onFailure", Error));
        }

        [Test]
        public void MatchState_S1_S4_NullThrowsOnlyOnItsPath_AndAnExceptionPassesThrough()
        {
            Func<int, Token, string> nullOnSuccess = null;
            Func<string, Token, string> nullOnFailure = null;
            AssertThrowsTheNullReference(() => Ok.Match(State, nullOnSuccess, (e, s) => e));
            AssertThrowsTheNullReference(() => Err.Match(State, (x, s) => "s", nullOnFailure));
            Assert.That(Ok.Match(State, (x, s) => "s", nullOnFailure), Is.EqualTo("s"));
            Assert.That(Err.Match(State, nullOnSuccess, (e, s) => e), Is.EqualTo(Error));
            Func<int, Token, string> throwOnSuccess = (x, s) => throw Boom;
            Func<string, Token, string> throwOnFailure = (e, s) => throw Boom;
            AssertThrowsBoom(() => Ok.Match(State, throwOnSuccess, (e, s) => e));
            AssertThrowsBoom(() => Err.Match(State, (x, s) => "s", throwOnFailure));
        }

        // ---- MapError ------------------------------------------------------------------------------

        [Test]
        public void MapErrorState_S2_S3_RunsTheSelectorOnceWithTheErrorAndTheState_OnlyOnFailure()
        {
            var trace = new Trace();
            Func<string, Token, int> errorSelector = (e, s) =>
            {
                trace.Add("errorSelector", e);
                trace.Add("state", s);
                return e.Length;
            };

            Expect.Equal(Err.MapError(State, errorSelector), Result<int, int>.Failure(Error.Length));
            Expect.Equal(trace, Called("errorSelector", Error));

            trace = new Trace();
            Expect.Equal(Ok.MapError(State, errorSelector), Result<int, int>.Success(Value));
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran off-path");
        }

        [Test]
        public void MapErrorState_S1_S4_NullThrowsOnlyOnFailure_AndAnExceptionPassesThrough()
        {
            Func<string, Token, int> nullSelector = null;
            AssertThrowsTheNullReference(() => Err.MapError(State, nullSelector));
            Expect.Equal(Ok.MapError(State, nullSelector), Result<int, int>.Success(Value));
            Func<string, Token, int> thrower = (e, s) => throw Boom;
            AssertThrowsBoom(() => Err.MapError(State, thrower));
        }

        // ---- OrElse --------------------------------------------------------------------------------

        [Test]
        public void OrElseState_S2_S3_RunsTheFallbackOnceWithTheState_OnlyOnFailure()
        {
            var trace = new Trace();
            Func<Token, Result<int, string>> fallback = s =>
            {
                trace.Add("state", s);
                return Result<int, string>.Success(7);
            };

            Expect.Equal(Err.OrElse(State, fallback), Result<int, string>.Success(7));
            Expect.Equal(trace, TraceOf(("state", State)));

            trace = new Trace();
            Expect.Equal(Ok.OrElse(State, fallback), Ok);
            Assert.That(trace.Count, Is.EqualTo(0), "the fallback ran off-path");
        }

        [Test]
        public void OrElseState_S1_S4_NullThrowsOnlyOnFailure_AndAnExceptionPassesThrough()
        {
            Func<Token, Result<int, string>> nullFallback = null;
            AssertThrowsTheNullReference(() => Err.OrElse(State, nullFallback));
            Expect.Equal(Ok.OrElse(State, nullFallback), Ok);
            // A typed delegate: since #238 a lambda that only throws fits the fallback of the asynchronous state overload
            // as well, so the call would be CS0121 (behavior-contract.md, section 10, B3).
            Func<Token, Result<int, string>> thrower = s => throw Boom;
            AssertThrowsBoom(() => Err.OrElse(State, thrower));
        }

        // ---- Finally -------------------------------------------------------------------------------

        [Test]
        public void FinallyState_S2_RunsTheFunctionOnceWithTheReceiverAndTheState()
        {
            foreach (var receiver in AsyncReceivers)
            {
                var trace = new Trace();

                var result = receiver.Finally(State, (r, s) =>
                {
                    trace.Add("finalFunc", r);
                    trace.Add("state", s);
                    return r.IsSuccess ? "s" : "f";
                });

                Assert.That(result, Is.EqualTo(receiver.IsSuccess ? "s" : "f"), Describe.Value(receiver));
                Expect.Equal(trace, Called("finalFunc", receiver), Describe.Value(receiver));
            }
        }

        [Test]
        public void FinallyState_S1_S4_NullThrows_AndAnExceptionPassesThrough()
        {
            Func<Result<int, string>, Token, string> nullFunc = null;
            AssertThrowsTheNullReference(() => Ok.Finally(State, nullFunc));
            AssertThrowsTheNullReference(() => Err.Finally(State, nullFunc));
            Func<Result<int, string>, Token, string> thrower = (r, s) => throw Boom;
            AssertThrowsBoom(() => Ok.Finally(State, thrower));
            AssertThrowsBoom(() => Err.Finally(State, thrower));
        }

        // ---- TapError ------------------------------------------------------------------------------

        [Test]
        public void TapErrorState_S2_S3_RunsTheActionOnceWithTheErrorAndTheState_OnlyOnFailure()
        {
            var trace = new Trace();
            Action<string, Token> action = (e, s) =>
            {
                trace.Add("action", e);
                trace.Add("state", s);
            };

            Expect.Equal(Err.TapError(State, action), Err);
            Expect.Equal(trace, Called("action", Error));

            trace = new Trace();
            Expect.Equal(Ok.TapError(State, action), Ok);
            Assert.That(trace.Count, Is.EqualTo(0), "the action ran off-path");
        }

        [Test]
        public void TapErrorState_S1_S4_NullThrowsOnlyOnFailure_AndAnExceptionPassesThrough()
        {
            Action<string, Token> nullAction = null;
            AssertThrowsTheNullReference(() => Err.TapError(State, nullAction));
            Expect.Equal(Ok.TapError(State, nullAction), Ok);
            // A lambda that only throws would bind the overload reserved for #105 (CS0619): the action is typed.
            Action<string, Token> throwing = (e, s) => throw Boom;
            AssertThrowsBoom(() => Err.TapError(State, throwing));
        }

        // ---- Check ---------------------------------------------------------------------------------

        [Test]
        public void CheckState_S2_S3_RunsTheBinderOnceWithTheValueAndTheState_OnlyOnSuccess()
        {
            var trace = new Trace();
            Func<int, Token, Result<string, string>> pass = (x, s) =>
            {
                trace.Add("binder", x);
                trace.Add("state", s);
                return Result<string, string>.Success("discarded");
            };
            Func<int, Token, Result<string, string>> fail = (x, s) =>
            {
                trace.Add("binder", x);
                trace.Add("state", s);
                return Result<string, string>.Failure("c" + x);
            };

            Expect.Equal(Ok.Check(State, pass), Ok);
            Expect.Equal(trace, Called("binder", Value));

            trace = new Trace();
            Expect.Equal(Ok.Check(State, fail), Result<int, string>.Failure("c" + Value));
            Expect.Equal(trace, Called("binder", Value));

            trace = new Trace();
            Expect.Equal(Err.Check(State, fail), Err);
            Assert.That(trace.Count, Is.EqualTo(0), "the binder ran off-path");
        }

        [Test]
        public void CheckState_S1_S4_NullThrowsOnlyOnSuccess_AndAnExceptionPassesThrough()
        {
            Func<int, Token, Result<string, string>> nullBinder = null;
            AssertThrowsTheNullReference(() => Ok.Check(State, nullBinder));
            Expect.Equal(Err.Check(State, nullBinder), Err);
            Func<int, Token, Result<string, string>> thrower = (x, s) => throw Boom;
            AssertThrowsBoom(() => Ok.Check(State, thrower));
        }

        // ---- EnsureWith ----------------------------------------------------------------------------

        [Test]
        public void EnsureWithState_S2_S3_RunsThePredicateOnSuccess_AndTheFactoryOnlyWhenItFails_BothWithTheState()
        {
            var trace = new Trace();
            Func<int, Token, string> factory = (x, s) =>
            {
                trace.Add("errorFactory", x);
                trace.Add("state", s);
                return "w" + x;
            };
            Func<int, Token, bool> pass = (x, s) =>
            {
                trace.Add("predicate", x);
                trace.Add("state", s);
                return true;
            };
            Func<int, Token, bool> fail = (x, s) =>
            {
                trace.Add("predicate", x);
                trace.Add("state", s);
                return false;
            };

            Expect.Equal(Ok.EnsureWith(State, pass, factory), Ok);
            Expect.Equal(trace, Called("predicate", Value));

            trace = new Trace();
            Expect.Equal(Ok.EnsureWith(State, fail, factory), Result<int, string>.Failure("w" + Value));
            Expect.Equal(trace, TraceOf(("predicate", Value), ("state", State), ("errorFactory", Value), ("state", State)));

            trace = new Trace();
            Expect.Equal(Err.EnsureWith(State, fail, factory), Err);
            Assert.That(trace.Count, Is.EqualTo(0), "a callback ran off-path");
        }

        [Test]
        public void EnsureWithState_S1_S4_NullThrowsOnlyWhereItRuns_AndAnExceptionPassesThrough()
        {
            Func<int, Token, bool> nullPredicate = null;
            Func<int, Token, string> nullFactory = null;
            AssertThrowsTheNullReference(() => Ok.EnsureWith(State, nullPredicate, (x, s) => "w"));
            AssertThrowsTheNullReference(() => Ok.EnsureWith(State, (x, s) => false, nullFactory));
            Expect.Equal(Ok.EnsureWith(State, (x, s) => true, nullFactory), Ok);
            Expect.Equal(Err.EnsureWith(State, nullPredicate, nullFactory), Err);
            AssertThrowsBoom(() => Ok.EnsureWith(State, (int x, Token s) => throw Boom, (x, s) => "w"));
            AssertThrowsBoom(() => Ok.EnsureWith(State, (x, s) => false, (int x, Token s) => throw Boom));
        }

        // ---- a value-type state --------------------------------------------------------------------

        [Test]
        public void State_AValueTupleState_ReachesEveryCallbackAsItWasPassed()
        {
            var state = (factor: 10, label: "t");

            Expect.Equal(Ok.Map(state, (x, s) => s.label + x * s.factor), Result<string, string>.Success("t" + Value * 10));
            Expect.Equal(Ok.Ensure(state, (x, s) => x * s.factor > 100, "small"), Result<int, string>.Failure("small"));
            Assert.That(Err.Match(state, (x, s) => s.label, (e, s) => e + s.label), Is.EqualTo(Error + "t"));
        }
    }
}
