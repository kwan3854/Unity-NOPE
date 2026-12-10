using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Results
{
    /// <summary>
    /// How Result&lt;T, E&gt;, Maybe&lt;T&gt; and Unit print and split (#90; docs/testing/behavior-contract.md, section 2):
    /// ToString(), [DebuggerDisplay] and Deconstruct, including positional patterns at C# 9 (the .NET projects compile
    /// at LangVersion 9.0, as Unity 2022.3 does).
    /// </summary>
    public sealed class DisplayTests
    {
        private enum Code
        {
            None = 0,
            NotFound = 7,
        }

        /// <summary>A struct with a text of its own.</summary>
        private readonly struct Point
        {
            private readonly int _x;
            private readonly int _y;

            public Point(int x, int y)
            {
                _x = x;
                _y = y;
            }

            public override string ToString() => "<" + _x + ";" + _y + ">";
        }

        /// <summary>A struct without a text of its own: ValueType.ToString() prints its type name.</summary>
        private struct Plain
        {
#pragma warning disable CS0649 // never assigned: the struct only has to exist
            public int Field;
#pragma warning restore CS0649
        }

        /// <summary>Says which format and which provider it was asked for, and what ToString() would print.</summary>
        private sealed class Formattable : IFormattable
        {
            public string ToString(string format, IFormatProvider formatProvider)
            {
                return "format " + (format ?? "null") + ", " + (ReferenceEquals(formatProvider, CultureInfo.InvariantCulture) ? "invariant" : "another provider");
            }

            public override string ToString() => "ToString()";
        }

        /// <summary>An error whose ToString() throws the given exception.</summary>
        private sealed class Throwing
        {
            private readonly Exception _exception;

            public Throwing(Exception exception)
            {
                _exception = exception;
            }

            public override string ToString() => throw _exception;
        }

        /// <summary>An error whose ToString() returns null.</summary>
        private sealed class NullText
        {
            public override string ToString() => null;
        }

        /// <summary>A culture whose decimal separator is a comma, built without culture data (IL2CPP has little).</summary>
        private static CultureInfo CommaCulture()
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberDecimalSeparator = ",";
            return culture;
        }

        private static void InCulture(CultureInfo culture, Action action)
        {
            var before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = culture;
            try
            {
                action();
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        // ---- Result<T, E>.ToString() --------------------------------------------------------------

        [Test]
        public void Result_ToString_NamesTheStateAndThePayload()
        {
            Assert.That(Result<int, string>.Success(42).ToString(), Is.EqualTo("Success(42)"));
            Assert.That(Result<int, string>.Failure("x").ToString(), Is.EqualTo("Failure(x)"), "no quotes");
            Assert.That(Result<string, string>.Success("x").ToString(), Is.EqualTo("Success(x)"), "no quotes");
            Assert.That(Result<int, string>.Failure("not enough gold").ToString(), Is.EqualTo("Failure(not enough gold)"));
            Assert.That(Result<int, Code>.Failure(Code.NotFound).ToString(), Is.EqualTo("Failure(NotFound)"), "an enum by its name");
            Assert.That(Result<bool, string>.Success(true).ToString(), Is.EqualTo("Success(True)"));
            Assert.That(Result<char, string>.Success('c').ToString(), Is.EqualTo("Success(c)"));
            Assert.That(Result<Point, string>.Success(new Point(1, 2)).ToString(), Is.EqualTo("Success(<1;2>)"), "a struct with a text of its own");
            Assert.That(Result<(int, int), string>.Success((1, 2)).ToString(), Is.EqualTo("Success((1, 2))"), "a tuple");
            Assert.That(Result<int, Plain>.Failure(default).ToString(), Is.EqualTo("Failure(" + typeof(Plain).FullName + ")"), "a struct without a text prints its type name");
        }

        [Test]
        public void Result_ToString_Default_IsAFailureWithTheDefaultError()
        {
            Assert.That(default(Result<int, string>).ToString(), Is.EqualTo("Failure(null)"), "a reference-type error");
            Assert.That(default(Result<string, int>).ToString(), Is.EqualTo("Failure(0)"), "a value-type error");
            Assert.That(default(Result<int, Code>).ToString(), Is.EqualTo("Failure(None)"), "an enum error");
            Assert.That(new Result<int, string>().ToString(), Is.EqualTo("Failure(null)"), "new()");
        }

        [Test]
        public void Result_ToString_ANullPayload_PrintsNull_AnEmptyTextPrintsNothing()
        {
            Assert.That(Result<string, string>.Success(null).ToString(), Is.EqualTo("Success(null)"));
            Assert.That(Result<string, string>.Failure(null).ToString(), Is.EqualTo("Failure(null)"));
            Assert.That(Result<int?, string>.Success(null).ToString(), Is.EqualTo("Success(null)"), "a nullable without a value");
            Assert.That(Result<int?, string>.Success(5).ToString(), Is.EqualTo("Success(5)"), "a nullable with a value");
            Assert.That(Result<string, string>.Success("").ToString(), Is.EqualTo("Success()"), "an empty string");
            Assert.That(Result<int, NullText>.Failure(new NullText()).ToString(), Is.EqualTo("Failure()"), "a ToString() that returns null");
        }

        [Test]
        public void Result_ToString_AFormattablePayload_PrintsInTheInvariantCulture()
        {
            InCulture(CommaCulture(), () =>
            {
                Assert.That(1.5.ToString(), Is.EqualTo("1,5"), "the culture of the test applies");
                Assert.That(Result<double, string>.Success(1.5).ToString(), Is.EqualTo("Success(1.5)"));
                Assert.That(Result<int, float>.Failure(0.25f).ToString(), Is.EqualTo("Failure(0.25)"));
                Assert.That(Result<decimal, string>.Success(2.5m).ToString(), Is.EqualTo("Success(2.5)"));
            });
            Assert.That(Result<Formattable, string>.Success(new Formattable()).ToString(), Is.EqualTo("Success(format null, invariant)"),
                "IFormattable.ToString(null, InvariantCulture), not ToString()");
            Assert.That(Result<int, Formattable>.Failure(new Formattable()).ToString(), Is.EqualTo("Failure(format null, invariant)"));
        }

        [Test]
        public void Result_ToString_NestedResultsAndMaybes_PrintTheirOwnText()
        {
            Assert.That(Result<Result<int, string>, string>.Success(Result<int, string>.Success(1)).ToString(), Is.EqualTo("Success(Success(1))"));
            Assert.That(Result<Result<int, string>, string>.Success(Result<int, string>.Failure("x")).ToString(), Is.EqualTo("Success(Failure(x))"));
            Assert.That(Result<int, Result<int, string>>.Failure(default).ToString(), Is.EqualTo("Failure(Failure(null))"));
            Assert.That(Result<Maybe<int>, string>.Success(Maybe<int>.None).ToString(), Is.EqualTo("Success(None)"));
            Assert.That(Result<Maybe<int>, string>.Success(Maybe<int>.From(3)).ToString(), Is.EqualTo("Success(Some(3))"));
            Assert.That(Result<Unit, string>.Success(Unit.Value).ToString(), Is.EqualTo("Success(())"));
            Assert.That(Result<Unit, string>.Failure("x").ToString(), Is.EqualTo("Failure(x)"));
        }

        [Test]
        public void Result_ToString_AnExceptionOfThePayloadsToString_PassesThrough()
        {
            var thrown = new FormatException("the error cannot print itself");

            Assert.That(Assert.Throws<FormatException>(() => Result<int, Throwing>.Failure(new Throwing(thrown)).ToString()), Is.SameAs(thrown), "the error");
            Assert.That(Assert.Throws<FormatException>(() => Result<Throwing, string>.Success(new Throwing(thrown)).ToString()), Is.SameAs(thrown), "the value");
            Assert.That(Result<Throwing, string>.Failure("x").ToString(), Is.EqualTo("Failure(x)"), "the absent side is not printed");
            Assert.That(Result<int, Throwing>.Success(1).ToString(), Is.EqualTo("Success(1)"), "the absent side is not printed");
        }

        [Test]
        public void Result_ToString_IsWhatStringFormatAndInterpolationPrint()
        {
            var success = Result<int, string>.Success(42);
            object boxed = Result<int, string>.Failure("x");

            Assert.That(string.Format(CultureInfo.InvariantCulture, "{0}", success), Is.EqualTo("Success(42)"));
            Assert.That($"{success}", Is.EqualTo("Success(42)"));
            Assert.That(boxed.ToString(), Is.EqualTo("Failure(x)"), "boxed");
            Assert.That(typeof(Result<int, string>).GetMethod(nameof(ToString), Type.EmptyTypes).DeclaringType, Is.EqualTo(typeof(Result<int, string>)), "Result's own override");
        }

        // ---- the message of Value on a failure --------------------------------------------------

        private const string ValueMessage = "Attempted to access Value of a failed Result.";

        private static InvalidOperationException ReadingValue<T, E>(Result<T, E> failure)
        {
            return Assert.Throws<InvalidOperationException>(() => { var _ = failure.Value; });
        }

        [Test]
        public void Result_Value_OnAFailure_TheMessageNamesTheErrorAsFailurePrintsIt()
        {
            Assert.That(ReadingValue(Result<int, Code>.Failure(Code.NotFound)).Message, Is.EqualTo(ValueMessage + " Error: NotFound"));
            Assert.That(ReadingValue(Result<int, string>.Failure("not enough gold")).Message, Is.EqualTo(ValueMessage + " Error: not enough gold"));
            Assert.That(ReadingValue(Result<string, int>.Failure(404)).Message, Is.EqualTo(ValueMessage + " Error: 404"), "a value-type error");
            Assert.That(ReadingValue(default(Result<int, string>)).Message, Is.EqualTo(ValueMessage + " Error: null"), "default");
            Assert.That(ReadingValue(default(Result<int, Code>)).Message, Is.EqualTo(ValueMessage + " Error: None"), "default of an enum error");
            Assert.That(ReadingValue(Result<int, Point>.Failure(new Point(1, 2))).Message, Is.EqualTo(ValueMessage + " Error: <1;2>"));
            Assert.That(ReadingValue(Result<int, NullText>.Failure(new NullText())).Message, Is.EqualTo(ValueMessage + " Error: "), "a ToString() that returns null");
            Assert.That(ReadingValue(Result<int, Result<int, string>>.Failure(Result<int, string>.Failure("x"))).Message, Is.EqualTo(ValueMessage + " Error: Failure(x)"));
            Assert.That(ReadingValue(Result<int, Formattable>.Failure(new Formattable())).Message, Is.EqualTo(ValueMessage + " Error: format null, invariant"));
            InCulture(CommaCulture(), () =>
                Assert.That(ReadingValue(Result<int, double>.Failure(1.5)).Message, Is.EqualTo(ValueMessage + " Error: 1.5"), "the invariant culture"));
        }

        [Test]
        public void Result_Value_OnAFailure_AnErrorThatCannotPrintItself_KeepsTheMessageWithoutTheError()
        {
            var thrown = ReadingValue(Result<int, Throwing>.Failure(new Throwing(new FormatException("the error cannot print itself"))));

            Assert.That(thrown.GetType(), Is.EqualTo(typeof(InvalidOperationException)), "always this exception type");
            Assert.That(thrown.Message, Is.EqualTo(ValueMessage), "the message of 1.6.0, without the error");
            Assert.That(thrown.InnerException, Is.Null);
        }

        // ---- Maybe<T>.ToString() ------------------------------------------------------------------

        [Test]
        public void Maybe_ToString_IsSomeOrNone()
        {
            Assert.That(Maybe<int>.From(42).ToString(), Is.EqualTo("Some(42)"));
            Assert.That(Maybe<int>.From(0).ToString(), Is.EqualTo("Some(0)"), "a value of zero is a value");
            Assert.That(Maybe<int>.None.ToString(), Is.EqualTo("None"));
            Assert.That(default(Maybe<int>).ToString(), Is.EqualTo("None"), "default");
            Assert.That(Maybe<string>.From("x").ToString(), Is.EqualTo("Some(x)"), "no quotes");
            Assert.That(Maybe<string>.From(null).ToString(), Is.EqualTo("None"), "null becomes None");
            Assert.That(Maybe<string>.From("").ToString(), Is.EqualTo("Some()"), "an empty string");
            Assert.That(Maybe<string>.From("None").ToString(), Is.EqualTo("Some(None)"), "a value never prints as None");
            Assert.That(Maybe<Code>.From(Code.NotFound).ToString(), Is.EqualTo("Some(NotFound)"));
            Assert.That(Maybe<Point>.From(new Point(1, 2)).ToString(), Is.EqualTo("Some(<1;2>)"));
            Assert.That(Maybe<NullText>.From(new NullText()).ToString(), Is.EqualTo("Some()"), "a ToString() that returns null");
            Assert.That(Maybe<Maybe<int>>.From(Maybe<int>.None).ToString(), Is.EqualTo("Some(None)"), "nested");
            Assert.That(Maybe<Result<int, string>>.From(default).ToString(), Is.EqualTo("Some(Failure(null))"), "nested");
            Assert.That(Maybe<Unit>.From(Unit.Value).ToString(), Is.EqualTo("Some(())"));
            Assert.That(((object)Maybe<int>.From(7)).ToString(), Is.EqualTo("Some(7)"), "boxed");
            Assert.That(typeof(Maybe<int>).GetMethod(nameof(ToString), Type.EmptyTypes).DeclaringType, Is.EqualTo(typeof(Maybe<int>)), "Maybe's own override");
        }

        [Test]
        public void Maybe_ToString_AFormattableValue_PrintsInTheInvariantCulture_AndAnExceptionPassesThrough()
        {
            InCulture(CommaCulture(), () =>
            {
                Assert.That(1.5.ToString(), Is.EqualTo("1,5"), "the culture of the test applies");
                Assert.That(Maybe<double>.From(1.5).ToString(), Is.EqualTo("Some(1.5)"));
            });
            Assert.That(Maybe<Formattable>.From(new Formattable()).ToString(), Is.EqualTo("Some(format null, invariant)"));

            var thrown = new FormatException("the value cannot print itself");
            Assert.That(Assert.Throws<FormatException>(() => Maybe<Throwing>.From(new Throwing(thrown)).ToString()), Is.SameAs(thrown));
        }

        // ---- Unit.ToString() ----------------------------------------------------------------------

        [Test]
        public void Unit_ToString_IsTheEmptyTuple()
        {
            Assert.That(Unit.Value.ToString(), Is.EqualTo("()"));
            Assert.That(default(Unit).ToString(), Is.EqualTo("()"));
            Assert.That(((object)new Unit()).ToString(), Is.EqualTo("()"), "boxed");
            Assert.That(string.Format(CultureInfo.InvariantCulture, "{0}", Unit.Value), Is.EqualTo("()"), "formatted");
            Assert.That(typeof(Unit).GetMethod(nameof(ToString), Type.EmptyTypes).DeclaringType, Is.EqualTo(typeof(Unit)), "Unit's own override");
        }

        // ---- [DebuggerDisplay] --------------------------------------------------------------------

        [Test]
        public void DebuggerDisplay_ResultAndMaybeShowToString_UnitShowsTheEmptyTuple()
        {
            Assert.That(DisplayOf(typeof(Result<,>)), Is.EqualTo("{ToString(),nq}"));
            Assert.That(DisplayOf(typeof(Maybe<>)), Is.EqualTo("{ToString(),nq}"));
            Assert.That(DisplayOf(typeof(Unit)), Is.EqualTo("()"));
        }

        private static string DisplayOf(Type type)
        {
            var attribute = type.GetCustomAttribute<DebuggerDisplayAttribute>(false);
            return attribute == null ? "no [DebuggerDisplay]" : attribute.Value;
        }

        // ---- Deconstruct --------------------------------------------------------------------------

        [Test]
        public void Result_Deconstruct_GivesTheStateTheValueAndTheError_TheAbsentSideIsDefault()
        {
            var (okState, okValue, okError) = Result<int, string>.Success(3);
            Assert.That(okState, Is.True, "success: isSuccess");
            Assert.That(okValue, Is.EqualTo(3), "success: value");
            Assert.That(okError, Is.Null, "success: error");

            var (errState, errValue, errError) = Result<int, string>.Failure("e1");
            Assert.That(errState, Is.False, "failure: isSuccess");
            Assert.That(errValue, Is.EqualTo(0), "failure: value");
            Assert.That(errError, Is.EqualTo("e1"), "failure: error");

            var (defaultState, defaultValue, defaultError) = default(Result<string, Code>);
            Assert.That(defaultState, Is.False, "default: isSuccess");
            Assert.That(defaultValue, Is.Null, "default: value");
            Assert.That(defaultError, Is.EqualTo(Code.None), "default: error");

            // The state is never confused with a bool payload, on either side.
            var (boolState, boolValue, boolError) = Result<bool, bool>.Failure(true);
            Assert.That(boolState, Is.False, "Result<bool, bool> failure: isSuccess");
            Assert.That(boolValue, Is.False, "Result<bool, bool> failure: value");
            Assert.That(boolError, Is.True, "Result<bool, bool> failure: error");

            Result<int, string>.Success(4).Deconstruct(out var called, out var value, out var error);
            Assert.That((called, value, error), Is.EqualTo((true, 4, (string)null)), "called as a method");
        }

        [Test]
        public void Result_Deconstruct_PositionalPatterns_PickThePath()
        {
            Assert.That(Describe(Result<int, string>.Success(3)), Is.EqualTo("value 3"));
            Assert.That(Describe(Result<int, string>.Failure("e1")), Is.EqualTo("error e1"));
            Assert.That(Describe(default), Is.EqualTo("error null"));

            Assert.That(Switch(Result<int, string>.Success(3)), Is.EqualTo("value 3"));
            Assert.That(Switch(Result<int, string>.Failure("e1")), Is.EqualTo("error e1"));

            Assert.That(Result<int, string>.Success(5) is (true, var five, _) && five == 5, Is.True, "is (true, var v, _)");
            Assert.That(Result<int, string>.Failure("e1") is (true, _, _), Is.False, "a failure does not match (true, ...)");
            Assert.That(Result<int, string>.Success(5) is (_, > 4, null), Is.True, "nested patterns");
        }

        // A switch expression over (true, ...) and (false, ...) is exhaustive: the projects treat warnings as errors, so
        // CS8509 would fail the build.
        private static string Describe(Result<int, string> result) => result switch
        {
            (true, var value, _) => "value " + value,
            (false, _, var error) => "error " + (error ?? "null"),
        };

        private static string Switch(Result<int, string> result)
        {
            switch (result)
            {
                case (true, var value, _):
                    return "value " + value;
                case (false, _, var error):
                    return "error " + error;
            }
        }

        [Test]
        public void Maybe_Deconstruct_GivesTheStateAndTheValue_NoneGivesDefault()
        {
            var (someState, someValue) = Maybe<int>.From(42);
            Assert.That(someState, Is.True, "value: hasValue");
            Assert.That(someValue, Is.EqualTo(42), "value: value");

            var (noneState, noneValue) = Maybe<string>.None;
            Assert.That(noneState, Is.False, "none: hasValue");
            Assert.That(noneValue, Is.Null, "none: value");

            var (defaultState, defaultValue) = default(Maybe<int>);
            Assert.That(defaultState, Is.False, "default: hasValue");
            Assert.That(defaultValue, Is.EqualTo(0), "default: value");

            var (falseState, falseValue) = Maybe<bool>.From(false);
            Assert.That(falseState, Is.True, "Maybe<bool> of false: hasValue");
            Assert.That(falseValue, Is.False, "Maybe<bool> of false: value");

            Maybe<string>.From("x").Deconstruct(out var called, out var text);
            Assert.That((called, text), Is.EqualTo((true, "x")), "called as a method");
        }

        [Test]
        public void Maybe_Deconstruct_PositionalPatterns_PickThePath()
        {
            Assert.That(Maybe<int>.From(42) is (true, var value) && value == 42, Is.True, "is (true, var v)");
            Assert.That(Maybe<int>.None is (true, _), Is.False, "None does not match (true, _)");
            Assert.That(DescribeMaybe(Maybe<int>.From(42)), Is.EqualTo("value 42"));
            Assert.That(DescribeMaybe(Maybe<int>.None), Is.EqualTo("none"));
        }

        private static string DescribeMaybe(Maybe<int> maybe) => maybe switch
        {
            (true, var value) => "value " + value,
            (false, _) => "none",
        };

#if UNITY_5_3_OR_NEWER
        // ---- Debug.Log --------------------------------------------------------------------------------

        /// <summary>Debug.Log(object) prints ToString(): in the editor, in a Mono player and in an IL2CPP player.</summary>
        [Test]
        [Category("UnityOnly")]
        public void DebugLog_PrintsTheText()
        {
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Log, "Success(42)");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Log, "Failure(not enough gold)");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Log, "Failure(null)");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Log, "Some(1.5)");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Log, "None");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Log, "Success(())");

            UnityEngine.Debug.Log(Result<int, string>.Success(42));
            UnityEngine.Debug.Log(Result<int, string>.Failure("not enough gold"));
            UnityEngine.Debug.Log(default(Result<int, string>));
            UnityEngine.Debug.Log(Maybe<double>.From(1.5));
            UnityEngine.Debug.Log(Maybe<int>.None);
            UnityEngine.Debug.Log(Result<Unit, string>.Success(Unit.Value));
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }
#endif
    }
}
