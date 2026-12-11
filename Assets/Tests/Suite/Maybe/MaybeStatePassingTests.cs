using System;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Maybes
{
    /// <summary>
    /// The state-passing overloads of Maybe (#81): Map, Bind, Tap, Where, Match and ToResultWith take a state before
    /// their callbacks and pass it to every callback as the last argument. The rules S1 to S4
    /// (behavior-contract.md, section 3) hold as in the overload without a state. The state here is a reference, so a
    /// trace shows that the callback got that very instance; the laws are in Suite/Laws/StatePassingLawTests.cs.
    /// </summary>
    public sealed class MaybeStatePassingTests
    {
        /// <summary>A state that equals only itself.</summary>
        private sealed class Token
        {
            private readonly string _name;

            public Token(string name) => _name = name;

            public override string ToString() => _name;
        }

        private const int Value = 42;

        private static readonly Maybe<int> Some = Maybe<int>.From(Value);

        private static readonly Token State = new Token("state");

        private static readonly InvalidOperationException Boom = new InvalidOperationException("boom");

        private static Trace Called(string name, object argument)
        {
            var trace = new Trace();
            trace.Add(name, argument);
            trace.Add("state", State);
            return trace;
        }

        private static Trace StateOnly()
        {
            var trace = new Trace();
            trace.Add("state", State);
            return trace;
        }

        private static void AssertThrowsTheNullReference<T>(Func<T> call)
        {
            var outcome = Outcome<T>.Capture(call);
            Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Threw));
            Assert.That(outcome.Exception, Is.TypeOf<NullReferenceException>());
        }

        private static void AssertThrowsBoom<T>(Func<T> call) => Expect.Equal(Outcome<T>.Capture(call), Outcome<T>.Threw(Boom));

        // ---- Map -----------------------------------------------------------------------------------

        [Test]
        public void MapState_S2_RunsTheSelectorOnceWithTheValueAndTheState_OnlyWithAValue()
        {
            var trace = new Trace();
            Func<int, Token, string> selector = (x, s) =>
            {
                trace.Add("selector", x);
                trace.Add("state", s);
                return "v" + x;
            };

            Expect.Equal(Some.Map(State, selector), Maybe<string>.From("v" + Value));
            Expect.Equal(trace, Called("selector", Value));

            trace = new Trace();
            Expect.Equal(Maybe<int>.None.Map(State, selector), Maybe<string>.None);
            Assert.That(trace.Count, Is.EqualTo(0), "the selector ran without a value");
        }

        [Test]
        public void MapState_S1_S4_NullThrowsOnlyWithAValue_AndAnExceptionPassesThrough()
        {
            Func<int, Token, string> nullSelector = null;
            Func<int, Token, string> thrower = (x, s) => throw Boom;
            AssertThrowsTheNullReference(() => Some.Map(State, nullSelector));
            Expect.Equal(Maybe<int>.None.Map(State, nullSelector), Maybe<string>.None);
            AssertThrowsBoom(() => Some.Map(State, thrower));
        }

        // ---- Bind ----------------------------------------------------------------------------------

        [Test]
        public void BindState_S2_RunsTheBinderOnceWithTheValueAndTheState_OnlyWithAValue()
        {
            var trace = new Trace();
            Func<int, Token, Maybe<string>> binder = (x, s) =>
            {
                trace.Add("binder", x);
                trace.Add("state", s);
                return Maybe<string>.From("b" + x);
            };

            Expect.Equal(Some.Bind(State, binder), Maybe<string>.From("b" + Value));
            Expect.Equal(trace, Called("binder", Value));

            trace = new Trace();
            Expect.Equal(Maybe<int>.None.Bind(State, binder), Maybe<string>.None);
            Assert.That(trace.Count, Is.EqualTo(0), "the binder ran without a value");
        }

        [Test]
        public void BindState_S1_S4_NullThrowsOnlyWithAValue_AndAnExceptionPassesThrough()
        {
            Func<int, Token, Maybe<string>> nullBinder = null;
            Func<int, Token, Maybe<string>> thrower = (x, s) => throw Boom;
            AssertThrowsTheNullReference(() => Some.Bind(State, nullBinder));
            Expect.Equal(Maybe<int>.None.Bind(State, nullBinder), Maybe<string>.None);
            AssertThrowsBoom(() => Some.Bind(State, thrower));
        }

        // ---- Tap -----------------------------------------------------------------------------------

        [Test]
        public void TapState_S2_RunsTheActionOnceWithTheValueAndTheState_OnlyWithAValue()
        {
            var trace = new Trace();
            Action<int, Token> action = (x, s) =>
            {
                trace.Add("action", x);
                trace.Add("state", s);
            };

            Expect.Equal(Some.Tap(State, action), Some);
            Expect.Equal(trace, Called("action", Value));

            trace = new Trace();
            Expect.Equal(Maybe<int>.None.Tap(State, action), Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0), "the action ran without a value");
        }

        [Test]
        public void TapState_S1_S4_NullThrowsOnlyWithAValue_AndAnExceptionPassesThrough()
        {
            Action<int, Token> nullAction = null;
            AssertThrowsTheNullReference(() => Some.Tap(State, nullAction));
            Expect.Equal(Maybe<int>.None.Tap(State, nullAction), Maybe<int>.None);
            // A lambda that only throws would bind the overload reserved for #105 (CS0619): the action is typed.
            Action<int, Token> throwing = (x, s) => throw Boom;
            AssertThrowsBoom(() => Some.Tap(State, throwing));
        }

        // ---- Where ---------------------------------------------------------------------------------

        [Test]
        public void WhereState_S2_RunsThePredicateOnceWithTheValueAndTheState_OnlyWithAValue()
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

            Expect.Equal(Some.Where(State, pass), Some);
            Expect.Equal(trace, Called("predicate", Value));

            trace = new Trace();
            Expect.Equal(Some.Where(State, fail), Maybe<int>.None);
            Expect.Equal(trace, Called("predicate", Value));

            trace = new Trace();
            Expect.Equal(Maybe<int>.None.Where(State, pass), Maybe<int>.None);
            Assert.That(trace.Count, Is.EqualTo(0), "the predicate ran without a value");
        }

        [Test]
        public void WhereState_S1_S4_NullThrowsOnlyWithAValue_AndAnExceptionPassesThrough()
        {
            Func<int, Token, bool> nullPredicate = null;
            AssertThrowsTheNullReference(() => Some.Where(State, nullPredicate));
            Expect.Equal(Maybe<int>.None.Where(State, nullPredicate), Maybe<int>.None);
            AssertThrowsBoom(() => Some.Where(State, (int x, Token s) => throw Boom));
        }

        // ---- Match ---------------------------------------------------------------------------------

        [Test]
        public void MatchState_S2_RunsExactlyOneCallbackOnceWithTheState()
        {
            var trace = new Trace();
            Func<int, Token, string> onValue = (x, s) =>
            {
                trace.Add("onValue", x);
                trace.Add("state", s);
                return "v" + x;
            };
            Func<Token, string> onNone = s =>
            {
                trace.Add("state", s);
                return "none";
            };

            Assert.That(Some.Match(State, onValue, onNone), Is.EqualTo("v" + Value));
            Expect.Equal(trace, Called("onValue", Value));

            trace = new Trace();
            Assert.That(Maybe<int>.None.Match(State, onValue, onNone), Is.EqualTo("none"));
            Expect.Equal(trace, StateOnly());
        }

        [Test]
        public void MatchState_S1_S4_NullThrowsOnlyOnItsPath_AndAnExceptionPassesThrough()
        {
            Func<int, Token, string> nullOnValue = null;
            Func<Token, string> nullOnNone = null;
            Func<int, Token, string> throwOnValue = (x, s) => throw Boom;
            Func<Token, string> throwOnNone = s => throw Boom;
            AssertThrowsTheNullReference(() => Some.Match(State, nullOnValue, s => "none"));
            AssertThrowsTheNullReference(() => Maybe<int>.None.Match(State, (x, s) => "v", nullOnNone));
            Assert.That(Some.Match(State, (x, s) => "v", nullOnNone), Is.EqualTo("v"));
            Assert.That(Maybe<int>.None.Match(State, nullOnValue, s => "none"), Is.EqualTo("none"));
            AssertThrowsBoom(() => Some.Match(State, throwOnValue, s => "none"));
            AssertThrowsBoom(() => Maybe<int>.None.Match(State, (x, s) => "v", throwOnNone));
        }

        // ---- ToResultWith --------------------------------------------------------------------------

        [Test]
        public void ToResultWithState_RunsTheFactoryOnceWithTheState_OnlyWithoutAValue()
        {
            var trace = new Trace();
            Func<Token, string> errorFactory = s =>
            {
                trace.Add("state", s);
                return "missing";
            };

            Expect.Equal(Maybe<int>.None.ToResultWith(State, errorFactory), Result<int, string>.Failure("missing"));
            Expect.Equal(trace, StateOnly());

            trace = new Trace();
            Expect.Equal(Some.ToResultWith(State, errorFactory), Result<int, string>.Success(Value));
            Assert.That(trace.Count, Is.EqualTo(0), "the factory ran with a value");
        }

        [Test]
        public void ToResultWithState_S1_S4_NullThrowsOnlyWithoutAValue_AndAnExceptionPassesThrough()
        {
            Func<Token, string> nullFactory = null;
            Func<Token, string> thrower = s => throw Boom;
            AssertThrowsTheNullReference(() => Maybe<int>.None.ToResultWith(State, nullFactory));
            Expect.Equal(Some.ToResultWith(State, nullFactory), Result<int, string>.Success(Value));
            AssertThrowsBoom(() => Maybe<int>.None.ToResultWith(State, thrower));
        }

        // ---- a value-type state --------------------------------------------------------------------

        [Test]
        public void State_AValueTupleState_ReachesEveryCallbackAsItWasPassed()
        {
            var state = (factor: 10, label: "t");

            Expect.Equal(Some.Map(state, (x, s) => s.label + x * s.factor), Maybe<string>.From("t" + Value * 10));
            Expect.Equal(Some.Where(state, (x, s) => x * s.factor < 100), Maybe<int>.None);
            Assert.That(Maybe<int>.None.Match(state, (x, s) => "v", s => s.label + s.factor), Is.EqualTo("t10"));
            Expect.Equal(Maybe<int>.None.ToResultWith(state, s => s.label), Result<int, string>.Failure("t"));
        }
    }
}
